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

        return orders
            .SelectMany(order => order.Items
                .Where(i => i.RoundNumber is not null &&
                            (stationId is null || i.StationId == stationId) &&
                            (stationType is null || i.StationType == stationType))
                .GroupBy(i => i.RoundNumber!.Value)
                .Select(round => ToTicket(order, round.Key, round.ToList(), openStatuses, tableNumbers)))
            .OrderBy(ticket => ticket.FiredAt)
            .ToList();
    }

    private static KitchenTicketResponse ToTicket(
        Order order,
        int roundNumber,
        IReadOnlyList<OrderItem> items,
        OrderItemStatus[] openStatuses,
        Dictionary<Guid, int> tableNumbers)
    {
        var started = items.Any(i => i.Status is OrderItemStatus.InProgress or OrderItemStatus.Ready or OrderItemStatus.Served);
        var sentAt = items.Min(i => i.SentAt) ?? order.CreatedAt;
        int? tableNumber = order.TableId is { } id && tableNumbers.TryGetValue(id, out var n) ? n : null;

        return new KitchenTicketResponse(
            order.Id,
            order.OrderNumber,
            tableNumber,
            roundNumber,
            sentAt,
            roundNumber > 1 && !started && items.Any(i => i.IsActive),
            items.Where(i => openStatuses.Contains(i.Status)).Min(i => i.FiredAt) ?? items.Min(i => i.FiredAt) ?? sentAt,
            items.OrderBy(i => i.Course).ThenBy(i => i.FiredAt).Select(i => new KitchenTicketItemResponse(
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