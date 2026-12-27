using RestaurantOS.Application.Common;
using RestaurantOS.Application.Common.Exceptions;
using RestaurantOS.Application.Common.Interfaces;
using RestaurantOS.Application.Menu;
using RestaurantOS.Domain.Entities;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Application.Kitchen;

public class KitchenService : IKitchenService
{
    private static readonly OrderItemStatus[] OpenAtStation =
        [OrderItemStatus.Held, OrderItemStatus.Pending, OrderItemStatus.InProgress];

    // A station is finished with a ready item, but the pass still has to send it out.
    private static readonly OrderItemStatus[] OpenOnPass = [.. OpenAtStation, OrderItemStatus.Ready];

    private readonly IOrderRepository _orderRepository;
    private readonly ITableRepository _tableRepository;
    private readonly IStationRepository _stationRepository;
    private readonly IUserRepository _userRepository;
    private readonly ICurrentUserService _currentUser;
    private readonly TimeProvider _timeProvider;

    public KitchenService(
        IOrderRepository orderRepository,
        ITableRepository tableRepository,
        IStationRepository stationRepository,
        IUserRepository userRepository,
        ICurrentUserService currentUser,
        TimeProvider timeProvider)
    {
        _orderRepository = orderRepository;
        _tableRepository = tableRepository;
        _stationRepository = stationRepository;
        _userRepository = userRepository;
        _currentUser = currentUser;
        _timeProvider = timeProvider;
    }

    public async Task<IReadOnlyList<KitchenTicketResponse>> GetTicketsAsync(
        Guid? stationId,
        PreparationStation? stationType,
        CancellationToken cancellationToken = default)
    {
        if (stationId is { } id)
        {
            var station = await _stationRepository.GetByIdAsync(id, cancellationToken)
                ?? throw new NotFoundException("Station", id);

            EnsureCanView(station.Type);
            return await BuildTicketsAsync(id, null, OpenAtStation, cancellationToken);
        }

        if (stationType is { } type)
        {
            EnsureCanView(type);
            return await BuildTicketsAsync(null, type, OpenOnPass, cancellationToken);
        }

        if (!_currentUser.IsInRole(UserRole.Manager))
            throw new ForbiddenException("Only managers can view all stations at once.");

        return await BuildTicketsAsync(null, null, OpenOnPass, cancellationToken);
    }

    public async Task<KitchenStatsResponse> GetStatsAsync(
        PreparationStation? stationType,
        CancellationToken cancellationToken = default)
    {
        if (stationType is { } type)
            EnsureCanView(type);
        else if (!_currentUser.IsInRole(UserRole.Manager))
            throw new ForbiddenException("Only managers can view stats for all stations at once.");

        var times = await _orderRepository.GetTicketTimesSinceAsync(
            RestaurantClock.StartOfDayUtc(RestaurantClock.Today(_timeProvider)),
            stationType,
            cancellationToken);

        if (times.Count == 0)
            return new KitchenStatsResponse(0, null);

        var averageSeconds = times.Average(t => (t.ReadyAt - t.FiredAt).TotalSeconds);
        return new KitchenStatsResponse(times.Count, (int)Math.Round(averageSeconds));
    }

    private void EnsureCanView(PreparationStation type)
    {
        if (_currentUser.IsInRole(UserRole.Manager))
            return;

        var allowed = type switch
        {
            PreparationStation.Kitchen => _currentUser.IsInRole(UserRole.Kitchen),
            PreparationStation.Bar => _currentUser.IsInRole(UserRole.Bar),
            _ => false
        };

        if (!allowed)
            throw new ForbiddenException($"Your role cannot view {type.ToString().ToLowerInvariant()} tickets.");
    }

    private async Task<IReadOnlyList<KitchenTicketResponse>> BuildTicketsAsync(
        Guid? stationId,
        PreparationStation? stationType,
        OrderItemStatus[] openStatuses,
        CancellationToken cancellationToken)
    {
        var orders = await _orderRepository.GetWithKitchenItemsAsync(stationId, stationType, cancellationToken);
        var tables = await _tableRepository.GetAllAsync(cancellationToken);
        var tableNumbers = tables.ToDictionary(t => t.Id, t => t.TableNumber);
        var staffNames = (await _userRepository.GetAllAsync(cancellationToken)).ToDictionary(u => u.Id, u => u.FullName);

        return orders
            .Select(order => (Order: order, Items: order.Items
                .Where(i => i.RoundNumber is not null &&
                            (stationId is null || i.StationId == stationId) &&
                            (stationType is null || i.StationType == stationType))
                .ToList()))
            .OrderBy(ticket => OpenSince(ticket.Items, openStatuses))
            .ThenBy(ticket => ticket.Order.OrderNumber)
            .Select(ticket => ToTicket(ticket.Order, ticket.Items, openStatuses, tableNumbers, staffNames))
            .ToList();
    }

    // A round that arrived while older items were still open doesn't move the ticket, not even once those
    // are done. One that arrived on a finished ticket puts it behind the tables already waiting.
    private static DateTime OpenSince(IReadOnlyList<OrderItem> items, OrderItemStatus[] openStatuses) =>
        items
            .Select(i => i.SentAt!.Value)
            .Distinct()
            .OrderDescending()
            .First(sentAt => !items.Any(i =>
                i.SentAt < sentAt && (openStatuses.Contains(i.Status) || i.ReadyAt > sentAt)));

    private static KitchenTicketResponse ToTicket(
        Order order,
        IReadOnlyList<OrderItem> items,
        OrderItemStatus[] openStatuses,
        Dictionary<Guid, int> tableNumbers,
        Dictionary<Guid, string> staffNames)
    {
        // Not always round 1: that one may have been drinks only, which the kitchen never saw.
        var firstRound = items.Min(i => i.RoundNumber!.Value);
        int? tableNumber = order.TableId is { } id && tableNumbers.TryGetValue(id, out var n) ? n : null;

        return new KitchenTicketResponse(
            order.Id,
            order.OrderNumber,
            tableNumber,
            order.WaiterId is { } waiterId ? staffNames.GetValueOrDefault(waiterId) : null,
            order.CurrentCourse,
            order.NextCourse,
            items.Where(i => openStatuses.Contains(i.Status)).Min(i => i.FiredAt),
            items
                .OrderBy(i => i.RoundNumber)
                .ThenBy(i => i.Course)
                .ThenBy(i => i.CreatedAt)
                .GroupBy(i => (i.RoundNumber, i.Course, i.MenuItemId, i.MenuItemName, i.StationId, i.Notes, i.Allergens, i.SeatNumber, i.Status))
                .Select(group => ToLine(group.ToList(), firstRound))
                .ToList());
    }

    private static KitchenTicketItemResponse ToLine(IReadOnlyList<OrderItem> identical, int firstRound)
    {
        var item = identical[0];
        var roundNumber = item.RoundNumber!.Value;

        return new KitchenTicketItemResponse(
            identical.Select(i => i.Id).ToList(),
            item.MenuItemName,
            identical.Sum(i => i.Quantity),
            item.Course,
            item.SeatNumber,
            item.Notes,
            item.Allergens.ToList(),
            item.Status,
            item.StationId,
            item.StationName,
            roundNumber,
            item.SentAt!.Value,
            roundNumber > firstRound && item.Status is OrderItemStatus.Held or OrderItemStatus.Pending,
            identical.Min(i => i.FiredAt));
    }
}