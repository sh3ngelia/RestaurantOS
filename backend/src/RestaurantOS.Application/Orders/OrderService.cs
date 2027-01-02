using FluentValidation;
using RestaurantOS.Application.Common;
using RestaurantOS.Application.Common.Exceptions;
using RestaurantOS.Application.Common.Interfaces;
using RestaurantOS.Domain.Common;
using RestaurantOS.Domain.Entities;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Application.Orders;

public class OrderService : IOrderService
{
    private readonly IOrderRepository _orderRepository;
    private readonly ITableRepository _tableRepository;
    private readonly IUserRepository _userRepository;
    private readonly IMenuItemRepository _menuItemRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUser;
    private readonly IKitchenNotifier _kitchenNotifier;                          // 1. ველი
    private readonly IValidator<OpenOrderRequest> _openValidator;
    private readonly IValidator<AddOrderItemRequest> _addItemValidator;
    private readonly IValidator<UpdateOrderItemQuantityRequest> _quantityValidator;
    private readonly IValidator<UpdateOrderItemRequest> _updateItemValidator;
    private readonly IValidator<MoveOrderItemsRequest> _moveItemsValidator;
    private readonly IValidator<MarkItemsReadyRequest> _itemsReadyValidator;
    private readonly IValidator<VoidOrderRequest> _voidValidator;
    private readonly IValidator<TakePaymentRequest> _paymentValidator;
    private readonly TimeProvider _timeProvider;

    public OrderService(
        IOrderRepository orderRepository,
        ITableRepository tableRepository,
        IUserRepository userRepository,
        IMenuItemRepository menuItemRepository,
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUser,
        IKitchenNotifier kitchenNotifier,                                         // 2. პარამეტრი
        IValidator<OpenOrderRequest> openValidator,
        IValidator<AddOrderItemRequest> addItemValidator,
        IValidator<UpdateOrderItemQuantityRequest> quantityValidator,
        IValidator<UpdateOrderItemRequest> updateItemValidator,
        IValidator<MoveOrderItemsRequest> moveItemsValidator,
        IValidator<MarkItemsReadyRequest> itemsReadyValidator,
        IValidator<VoidOrderRequest> voidValidator,
        IValidator<TakePaymentRequest> paymentValidator,
        TimeProvider timeProvider)
    {
        _orderRepository = orderRepository;
        _tableRepository = tableRepository;
        _userRepository = userRepository;
        _menuItemRepository = menuItemRepository;
        _unitOfWork = unitOfWork;
        _currentUser = currentUser;
        _kitchenNotifier = kitchenNotifier;                                       // 3. მინიჭება
        _openValidator = openValidator;
        _addItemValidator = addItemValidator;
        _quantityValidator = quantityValidator;
        _updateItemValidator = updateItemValidator;
        _moveItemsValidator = moveItemsValidator;
        _itemsReadyValidator = itemsReadyValidator;
        _voidValidator = voidValidator;
        _paymentValidator = paymentValidator;
        _timeProvider = timeProvider;
    }


    public async Task<IReadOnlyList<OrderResponse>> GetOpenAsync(Guid? tableId, CancellationToken cancellationToken = default)
    {
        var orders = await _orderRepository.GetOpenAsync(tableId, cancellationToken);
        var tables = await _tableRepository.GetAllAsync(cancellationToken);
        var tableNumbers = tables.ToDictionary(t => t.Id, t => t.TableNumber);

        return orders
            .Select(o => o.ToResponse(o.TableId is { } id && tableNumbers.TryGetValue(id, out var n) ? n : null))
            .ToList();
    }

    public async Task<OrderResponse> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var order = await GetOrderOrThrowAsync(id, cancellationToken);
        return await ToResponseAsync(order, cancellationToken);
    }

    public async Task<OrderResponse> OpenAsync(OpenOrderRequest request, CancellationToken cancellationToken = default)
    {
        await _openValidator.ValidateAndThrowAsync(request, cancellationToken);

        var table = await _tableRepository.GetByIdAsync(request.TableId, cancellationToken)
            ?? throw new NotFoundException("Table", request.TableId);

        if (table.Status != TableStatus.Occupied)
            table.Occupy();

        if (await _orderRepository.HasOpenOrderForTableAsync(table.Id, cancellationToken))
            throw new ConflictException($"Table {table.TableNumber} already has an open order.");

        var waiterId = _currentUser.UserId
            ?? throw new AuthenticationFailedException("Unknown user.");

        var orderNumber = await GenerateOrderNumberAsync(cancellationToken);

        var order = new Order(orderNumber, OrderType.DineIn, table.Id, waiterId, notes: request.Notes);
        _orderRepository.Add(order);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // Opening an order can seat the table: the floor refreshes on OrderChanged.
        await _kitchenNotifier.OrderChangedAsync(order.Id, [], cancellationToken);
        
        return order.ToResponse(table.TableNumber);
    }

    public async Task<OrderResponse> AddItemAsync(Guid orderId, AddOrderItemRequest request, CancellationToken cancellationToken = default)
    {
        await _addItemValidator.ValidateAndThrowAsync(request, cancellationToken);

        var order = await GetOrderOrThrowAsync(orderId, cancellationToken);

        var menuItem = await _menuItemRepository.GetByIdAsync(request.MenuItemId, cancellationToken)
            ?? throw new NotFoundException("Menu item", request.MenuItemId);

        order.AddItem(menuItem, request.Quantity, request.Course, request.Notes, request.SeatNumber, request.OptionIds);

        
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        
        await _kitchenNotifier.OrderChangedAsync(order.Id, order.Items.Select(i => i.StationId), cancellationToken);
        
        return await ToResponseAsync(order, cancellationToken);
    }

    public async Task<OrderResponse> UpdateItemQuantityAsync(Guid orderId, Guid itemId, UpdateOrderItemQuantityRequest request, CancellationToken cancellationToken = default)
    {
        await _quantityValidator.ValidateAndThrowAsync(request, cancellationToken);
        return await ChangeAsync(orderId, o => o.UpdateItemQuantity(itemId, request.Quantity), cancellationToken);
    }

    public async Task<OrderResponse> UpdateItemAsync(Guid orderId, Guid itemId, UpdateOrderItemRequest request, CancellationToken cancellationToken = default)
    {
        await _updateItemValidator.ValidateAndThrowAsync(request, cancellationToken);
        var order = await GetOrderOrThrowAsync(orderId, cancellationToken);

        if (request.OptionIds is not { } optionIds || order.Items.FirstOrDefault(i => i.Id == itemId) is not { } item)
            return await ApplyAsync(
                order,
                o => o.UpdateItem(itemId, request.Quantity, request.Course, request.Notes, request.SeatNumber),
                cancellationToken);

        var menuItem = await _menuItemRepository.GetByIdAsync(item.MenuItemId, cancellationToken)
            ?? throw new NotFoundException("Menu item", item.MenuItemId);

        return await ApplyAsync(
            order,
            o => o.UpdateItem(itemId, request.Quantity, request.Course, request.Notes, request.SeatNumber, menuItem, optionIds),
            cancellationToken);
    }

    public async Task<OrderResponse> MoveItemsAsync(Guid orderId, MoveOrderItemsRequest request, CancellationToken cancellationToken = default)
    {
        await _moveItemsValidator.ValidateAndThrowAsync(request, cancellationToken);
        return await ChangeAsync(orderId, o => o.MoveItems(request.ItemIds, request.Course), cancellationToken);
    }

    public Task<OrderResponse> RemoveItemAsync(Guid orderId, Guid itemId, CancellationToken cancellationToken = default) =>
        ChangeAsync(orderId, o => o.RemoveItem(itemId), cancellationToken);


    public async Task<OrderResponse> SendRoundAsync(Guid orderId, CancellationToken cancellationToken = default)
    {
        var order = await GetOrderOrThrowAsync(orderId, cancellationToken);

        // Availability is checked again at send time: the kitchen may have 86'd an item
        // after the waiter added it.
        var draftMenuItemIds = order.Items
            .Where(i => i.Status == OrderItemStatus.Draft)
            .Select(i => i.MenuItemId)
            .Distinct()
            .ToList();

        var unavailable = await _menuItemRepository.GetUnavailableIdsAsync(draftMenuItemIds, cancellationToken);

        return await ApplyAsync(order, o => o.SendRound(unavailable, _timeProvider.GetUtcNow().UtcDateTime), cancellationToken);
    }

    public Task<OrderResponse> FireNextCourseAsync(Guid orderId, CancellationToken cancellationToken = default) =>
        ChangeAsync(orderId, o => o.FireNextCourse(_timeProvider.GetUtcNow().UtcDateTime), cancellationToken);

    public Task<OrderResponse> StartItemAsync(Guid orderId, Guid itemId, CancellationToken cancellationToken = default) =>
        ChangeAsync(orderId, o => o.StartItem(itemId), cancellationToken);

    public async Task<OrderResponse> MarkItemReadyAsync(Guid orderId, Guid itemId, CancellationToken cancellationToken = default)
    {
        var order = await GetOrderOrThrowAsync(orderId, cancellationToken);
        OrderItem? dish = null;
        var response = await ApplyAsync(
            order,
            o => dish = o.MarkItemReady(itemId, _timeProvider.GetUtcNow().UtcDateTime),
            cancellationToken);

        if (dish is not null)
            await _kitchenNotifier.ItemReadyAsync(order.Id, response.TableNumber, dish.MenuItemName, cancellationToken);

        return response;
    }

    public async Task<OrderResponse> MarkItemsReadyAsync(Guid orderId, MarkItemsReadyRequest request, CancellationToken cancellationToken = default)
    {
        await _itemsReadyValidator.ValidateAndThrowAsync(request, cancellationToken);

        var order = await GetOrderOrThrowAsync(orderId, cancellationToken);
        IReadOnlyList<OrderItem> ready = [];
        var response = await ApplyAsync(
            order,
            o => ready = o.MarkItemsReady(request.ItemIds, _timeProvider.GetUtcNow().UtcDateTime),
            cancellationToken);

        // Once per dish: three of the same must not send the waiter three messages.
        foreach (var name in ready.Select(i => i.MenuItemName).Distinct())
            await _kitchenNotifier.ItemReadyAsync(order.Id, response.TableNumber, name, cancellationToken);

        return response;
    }

    public Task<OrderResponse> MarkItemServedAsync(Guid orderId, Guid itemId, CancellationToken cancellationToken = default) =>
        ChangeAsync(orderId, o => o.MarkItemServed(itemId, _timeProvider.GetUtcNow().UtcDateTime), cancellationToken);

    public async Task<OrderResponse> UndoItemReadyAsync(Guid orderId, Guid itemId, CancellationToken cancellationToken = default)
    {
        var order = await GetOrderOrThrowAsync(orderId, cancellationToken);
        OrderItem? dish = null;
        var response = await ApplyAsync(order, o => dish = o.UndoItemReady(itemId), cancellationToken);

        if (dish is not null)
            await _kitchenNotifier.ItemReadyUndoneAsync(order.Id, response.TableNumber, dish.MenuItemName, cancellationToken);

        return response;
    }

    public Task<OrderResponse> UndoItemServedAsync(Guid orderId, Guid itemId, CancellationToken cancellationToken = default) =>
        ChangeAsync(orderId, o => o.UndoItemServed(itemId), cancellationToken);

    public Task<OrderResponse> CancelItemAsync(Guid orderId, Guid itemId, CancellationToken cancellationToken = default) =>
        ChangeAsync(orderId, o => o.CancelItem(itemId), cancellationToken);


    public Task<OrderResponse> CloseAsync(Guid orderId, CancellationToken cancellationToken = default) =>
        EndAsync(orderId, (o, tableNumber, staffNames) => o.Close(tableNumber, staffNames), cancellationToken);

    public Task<OrderResponse> CancelAsync(Guid orderId, CancellationToken cancellationToken = default) =>
        EndAsync(orderId, (o, tableNumber, staffNames) => o.Cancel(tableNumber, staffNames), cancellationToken);

    public async Task<OrderResponse> VoidAsync(Guid orderId, VoidOrderRequest request, CancellationToken cancellationToken = default)
    {
        await _voidValidator.ValidateAndThrowAsync(request, cancellationToken);
        return await EndAsync(orderId, (o, tableNumber, staffNames) => o.Void(request.Reason, tableNumber, staffNames), cancellationToken);
    }

    public async Task<OrderResponse> PayAsync(Guid orderId, TakePaymentRequest request, CancellationToken cancellationToken = default)
    {
        await _paymentValidator.ValidateAndThrowAsync(request, cancellationToken);

        var receivedBy = _currentUser.UserId
            ?? throw new AuthenticationFailedException("Unknown user.");
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        return await ChangeAsync(orderId, o =>
        {
            if (request.ItemIds is { Count: > 0 } itemIds)
                o.AddPayment(itemIds, request.Method, request.Tip, receivedBy, now, request.AmountTendered);
            else
                o.AddPayment(request.Amount!.Value, request.Method, request.Tip, receivedBy, now, request.AmountTendered);
        }, cancellationToken);
    }

    private async Task<OrderResponse> EndAsync(
        Guid orderId,
        Action<Order, int?, IReadOnlyDictionary<Guid, string>> end,
        CancellationToken cancellationToken)
    {
        var order = await GetOrderOrThrowAsync(orderId, cancellationToken);
        var table = order.TableId is { } tableId ? await _tableRepository.GetByIdAsync(tableId, cancellationToken) : null;
        var staffNames = (await _userRepository.GetAllAsync(cancellationToken)).ToDictionary(u => u.Id, u => u.FullName);

        return await ApplyAsync(order, o => end(o, table?.TableNumber, staffNames), cancellationToken);
    }

    private async Task<OrderResponse> ChangeAsync(Guid orderId, Action<Order> change, CancellationToken cancellationToken)
    {
        var order = await GetOrderOrThrowAsync(orderId, cancellationToken);
        return await ApplyAsync(order, change, cancellationToken);
    }

    private async Task<OrderResponse> ApplyAsync(Order order, Action<Order> change, CancellationToken cancellationToken)
    {
        change(order);
        
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        
        await _kitchenNotifier.OrderChangedAsync(order.Id, order.Items.Select(i => i.StationId), cancellationToken);
        
        return await ToResponseAsync(order, cancellationToken);
    }

    private async Task<Order> GetOrderOrThrowAsync(Guid id, CancellationToken cancellationToken) =>
        await _orderRepository.GetByIdAsync(id, cancellationToken)
            ?? throw new NotFoundException("Order", id);

    private async Task<OrderResponse> ToResponseAsync(Order order, CancellationToken cancellationToken)
    {
        int? tableNumber = null;
        if (order.TableId is { } tableId)
            tableNumber = (await _tableRepository.GetByIdAsync(tableId, cancellationToken))?.TableNumber;

        return order.ToResponse(tableNumber);
    }

    // "261207-001": restaurant's local date + running number for that day
    private async Task<string> GenerateOrderNumberAsync(CancellationToken cancellationToken)
    {
        var today = RestaurantClock.Today(_timeProvider);
        var count = await _orderRepository.CountCreatedSinceAsync(RestaurantClock.StartOfDayUtc(today), cancellationToken);
        return $"{today:yyMMdd}-{count + 1:D3}";
    }
}