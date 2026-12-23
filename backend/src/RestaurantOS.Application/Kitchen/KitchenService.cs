using RestaurantOS.Application.Common;
using RestaurantOS.Application.Common.Exceptions;
using RestaurantOS.Application.Common.Interfaces;
using RestaurantOS.Application.Menu;
using RestaurantOS.Domain.Entities;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Application.Kitchen;

public class KitchenService : IKitchenService
{
    private static readonly OrderItemStatus[] StationStatuses =
        [OrderItemStatus.Held, OrderItemStatus.Pending, OrderItemStatus.InProgress];

    // The pass keeps a ticket until its order is closed, so finished items stay on it.
    private static readonly OrderItemStatus[] OverviewStatuses =
        [.. StationStatuses, OrderItemStatus.Ready, OrderItemStatus.Served, OrderItemStatus.Cancelled];

    private readonly IOrderRepository _orderRepository;
    private readonly ITableRepository _tableRepository;
    private readonly IStationRepository _stationRepository;
    private readonly ICurrentUserService _currentUser;
    private readonly TimeProvider _timeProvider;

    public KitchenService(
        IOrderRepository orderRepository,
        ITableRepository tableRepository,
        IStationRepository stationRepository,
        ICurrentUserService currentUser,
        TimeProvider timeProvider)
    {
        _orderRepository = orderRepository;
        _tableRepository = tableRepository;
        _stationRepository = stationRepository;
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
            return await BuildTicketsAsync(id, null, StationStatuses, cancellationToken);
        }

        if (stationType is { } type)
        {
            EnsureCanView(type);
            return await BuildTicketsAsync(null, type, OverviewStatuses, cancellationToken);
        }

        if (!_currentUser.IsInRole(UserRole.Manager))
            throw new ForbiddenException("Only managers can view all stations at once.");

        return await BuildTicketsAsync(null, null, OverviewStatuses, cancellationToken);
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
        OrderItemStatus[] statuses,
        CancellationToken cancellationToken)
    {
        var orders = await _orderRepository.GetWithKitchenItemsAsync(stationId, stationType, statuses, cancellationToken);
        var tables = await _tableRepository.GetAllAsync(cancellationToken);
        var tableNumbers = tables.ToDictionary(t => t.Id, t => t.TableNumber);

        return orders
            .SelectMany(order => order.Items
                .Where(i => i.RoundNumber is not null &&
                            (stationId is null || i.StationId == stationId) &&
                            (stationType is null || i.StationType == stationType))
                .GroupBy(i => i.RoundNumber!.Value)
                .Where(round => round.Any(i => statuses.Contains(i.Status)))
                .Select(round => ToTicket(order, round.Key, round.ToList(), statuses, tableNumbers)))
            .OrderBy(ticket => ticket.FiredAt)
            .ToList();
    }

    private static KitchenTicketResponse ToTicket(
        Order order,
        int roundNumber,
        IReadOnlyList<OrderItem> round,
        OrderItemStatus[] statuses,
        Dictionary<Guid, int> tableNumbers)
    {
        var items = round
            .Where(i => statuses.Contains(i.Status))
            .OrderBy(i => i.Course)
            .ThenBy(i => i.FiredAt)
            .ToList();

        // Checked on the whole round: a station's ticket no longer shows the items it has finished.
        var started = round.Any(i => i.Status is OrderItemStatus.InProgress or OrderItemStatus.Ready or OrderItemStatus.Served);
        var sentAt = round.Min(i => i.SentAt) ?? order.CreatedAt;
        int? tableNumber = order.TableId is { } id && tableNumbers.TryGetValue(id, out var n) ? n : null;

        return new KitchenTicketResponse(
            order.Id,
            order.OrderNumber,
            tableNumber,
            roundNumber,
            sentAt,
            roundNumber > 1 && !started && round.Any(i => i.IsActive),
            items.Where(i => i.IsActive).Min(i => i.FiredAt) ?? items.Min(i => i.FiredAt) ?? sentAt,
            items.Select(i => new KitchenTicketItemResponse(
                i.Id,
                i.MenuItemName,
                i.Quantity,
                i.Course,
                i.SeatNumber,
                i.Notes,
                i.Allergens.ToList(),
                i.Status,
                i.StationId,
                i.StationName,
                i.FiredAt)).ToList());
    }
}