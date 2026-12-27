using RestaurantOS.Application.Common;
using RestaurantOS.Application.Common.Exceptions;
using RestaurantOS.Application.Common.Interfaces;
using RestaurantOS.Application.Menu;
using RestaurantOS.Domain.Entities;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Application.Kitchen;

public class KitchenService : IKitchenService
{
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
            return await BuildTicketsAsync(new Screen(id, null), cancellationToken);
        }

        if (stationType is { } type)
        {
            EnsureCanView(type);
            return await BuildTicketsAsync(new Screen(null, type), cancellationToken);
        }

        if (!_currentUser.IsInRole(UserRole.Manager))
            throw new ForbiddenException("Only managers can view all stations at once.");

        return await BuildTicketsAsync(new Screen(null, null), cancellationToken);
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

    // One station, or the pass of a station type. The pass of all stations has neither.
    private sealed record Screen(Guid? StationId, PreparationStation? StationType)
    {
        public bool IsPass => StationId is null;

        // A station is finished with a ready item, but the pass still has to send it out.
        public bool IsOpen(OrderItem item) =>
            item.Status is OrderItemStatus.Held or OrderItemStatus.Pending or OrderItemStatus.InProgress ||
            (IsPass && item.Status == OrderItemStatus.Ready);

        // Kitchens that never mark items ready are finished once the item is served.
        public DateTime? FinishedAt(OrderItem item) => IsPass ? item.ServedAt : item.ReadyAt ?? item.ServedAt;

        public bool Makes(OrderItem item) =>
            (StationId is null || item.StationId == StationId) &&
            (StationType is null || item.StationType == StationType);
    }

    // Dish is set for a side.
    private sealed record TicketItem(OrderItem Item, IReadOnlyList<OrderItem> Sides, TicketItem? Dish = null, bool IsBelowDish = false);

    private async Task<IReadOnlyList<KitchenTicketResponse>> BuildTicketsAsync(Screen screen, CancellationToken cancellationToken)
    {
        var orders = await _orderRepository.GetWithKitchenItemsAsync(screen.StationId, screen.StationType, cancellationToken);
        var tables = await _tableRepository.GetAllAsync(cancellationToken);
        var tableNumbers = tables.ToDictionary(t => t.Id, t => t.TableNumber);
        var staffNames = (await _userRepository.GetAllAsync(cancellationToken)).ToDictionary(u => u.Id, u => u.FullName);

        return orders
            .Select(order => (Order: order, Items: ItemsOn(screen, order)))
            .OrderBy(ticket => OpenSince(ticket.Items, screen))
            .ThenBy(ticket => ticket.Order.OrderNumber)
            .Select(ticket => ToTicket(ticket.Order, ticket.Items, screen, tableNumbers, staffNames))
            .ToList();
    }

    // The pass sends a dish out with all its sides, so it also shows a side that the other pass makes.
    private static List<TicketItem> ItemsOn(Screen screen, Order order) =>
        order.Dishes()
            .Where(dish => dish.RoundNumber is not null)
            .SelectMany(dish =>
            {
                var ticketDish = new TicketItem(dish, order.SidesOf(dish).ToList());
                var areBelowDish = screen.IsPass && screen.Makes(dish);

                return ticketDish.Sides
                    .Select(side => new TicketItem(side, [], ticketDish, areBelowDish))
                    .Prepend(ticketDish);
            })
            .Where(i => i.IsBelowDish || screen.Makes(i.Item))
            .ToList();

    // A round that arrived while older items were still open doesn't move the ticket, not even once those
    // are done. One that arrived on a finished ticket puts it behind the tables already waiting.
    private static DateTime OpenSince(IReadOnlyList<TicketItem> items, Screen screen) =>
        items
            .Select(i => i.Item.SentAt!.Value)
            .Distinct()
            .OrderDescending()
            .First(sentAt => !items.Any(i =>
                i.Item.SentAt < sentAt && (screen.IsOpen(i.Item) || screen.FinishedAt(i.Item) > sentAt)));

    private static KitchenTicketResponse ToTicket(
        Order order,
        IReadOnlyList<TicketItem> items,
        Screen screen,
        Dictionary<Guid, int> tableNumbers,
        Dictionary<Guid, string> staffNames)
    {
        // Not always round 1: that one may have been drinks only, which the kitchen never saw.
        var firstRound = items.Min(i => i.Item.RoundNumber!.Value);
        int? tableNumber = order.TableId is { } id && tableNumbers.TryGetValue(id, out var n) ? n : null;

        return new KitchenTicketResponse(
            order.Id,
            order.OrderNumber,
            tableNumber,
            order.WaiterId is { } waiterId ? staffNames.GetValueOrDefault(waiterId) : null,
            order.CurrentCourse,
            order.NextCourse,
            items.Where(i => screen.IsOpen(i.Item)).Min(i => i.Item.FiredAt),
            items
                .Where(i => !i.IsBelowDish)
                .OrderBy(i => i.Item.RoundNumber)
                .ThenBy(i => i.Item.Course)
                .GroupBy(LineKey)
                .SelectMany(line => items
                    .Where(i => i.IsBelowDish && line.Contains(i.Dish))
                    .GroupBy(LineKey)
                    .Prepend(line))
                .Select(line => ToLine(line.ToList(), firstRound))
                .ToList());
    }

    // Items with the same key share a line. For a side only the name of its dish counts, since the mash
    // is the same for a rare and a medium steak.
    private static string LineKey(TicketItem ticketItem)
    {
        var (item, sides, dish, _) = ticketItem;

        return string.Join('\n',
        [
            item.RoundNumber,
            item.Course,
            item.MenuItemId,
            item.MenuItemName,
            item.StationId,
            item.Allergens,
            item.SeatNumber,
            item.Status,
            NotesFor(ticketItem),
            .. item.Options.Select(o => $"+ {o.Name} {o.Allergens}"),
            .. sides.Select(s => $"+ {s.MenuItemId} {s.MenuItemName}"),
            dish is null ? null : $"for {dish.Item.MenuItemName}"
        ]);
    }

    // The note of a dish can name an allergy, so whoever makes its side alone must see it too.
    private static string? NotesFor(TicketItem item) => item.IsBelowDish ? null : (item.Dish ?? item).Item.Notes;

    private static KitchenTicketItemResponse ToLine(IReadOnlyList<TicketItem> identical, int firstRound)
    {
        var (item, sides, dish, isBelowDish) = identical[0];
        var roundNumber = item.RoundNumber!.Value;

        return new KitchenTicketItemResponse(
            identical.Select(i => i.Item.Id).ToList(),
            item.MenuItemName,
            identical.Sum(i => i.Item.Quantity),
            item.Course,
            item.SeatNumber,
            NotesFor(identical[0]),
            item.Allergens.ToList(),
            item.Status,
            item.StationId,
            item.StationName,
            item.StationType,
            roundNumber,
            item.SentAt!.Value,
            roundNumber > firstRound && item.Status is OrderItemStatus.Held or OrderItemStatus.Pending,
            identical.Min(i => i.Item.FiredAt),
            item.Options.Select(o => new KitchenOptionResponse(o.Name, o.Allergens.ToList(), o.IsVariant)).ToList(),
            sides.Select(s => new KitchenSideResponse(s.MenuItemName, s.StationName)).ToList(),
            dish is null ? null : new KitchenSideOfResponse(dish.Item.MenuItemName, isBelowDish));
    }
}
