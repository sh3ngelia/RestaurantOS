using Microsoft.EntityFrameworkCore;
using RestaurantOS.Application.Common.Interfaces;
using RestaurantOS.Domain.Entities;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Infrastructure.Persistence.Repositories;

public class OrderRepository : IOrderRepository
{
    private readonly RestaurantDbContext _context;

    public OrderRepository(RestaurantDbContext context)
    {
        _context = context;
    }

    public async Task<Order?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await _context.Orders
            .WithItems()
            .Include(o => o.Payments)
            .AsSplitQuery()
            .FirstOrDefaultAsync(o => o.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Order>> GetOpenAsync(Guid? tableId = null, CancellationToken cancellationToken = default) =>
        await _context.Orders
            .AsNoTracking()
            .WithItems()
            .Include(o => o.Payments)
            .AsSplitQuery()
            .Where(o => o.Status == OrderStatus.Opened && (tableId == null || o.TableId == tableId))
            .OrderBy(o => o.CreatedAt)
            .ToListAsync(cancellationToken);

    public async Task<bool> HasOpenOrderForTableAsync(Guid tableId, CancellationToken cancellationToken = default) =>
        await _context.Orders.AnyAsync(o => o.TableId == tableId && o.Status == OrderStatus.Opened, cancellationToken);
    public async Task<int> CountCreatedSinceAsync(DateTime sinceUtc, CancellationToken cancellationToken = default) =>
        await _context.Orders
            .IgnoreQueryFilters()
            .CountAsync(o => o.CreatedAt >= sinceUtc, cancellationToken);

    public async Task<IReadOnlyList<Order>> GetWithKitchenItemsAsync(
        Guid? stationId,
        PreparationStation? stationType,
        CancellationToken cancellationToken = default) =>
        await _context.Orders
            .AsNoTracking()
            .WithItems()
            .Where(o => o.Status == OrderStatus.Opened &&
                        o.Items.Any(i => i.RoundNumber != null &&
                                         (stationId == null || i.StationId == stationId) &&
                                         (stationType == null || i.StationType == stationType)))
            .ToListAsync(cancellationToken);

    public async Task<int> CountOpenByWaiterAsync(Guid waiterId, CancellationToken cancellationToken = default) =>
        await _context.Orders.CountAsync(o => o.WaiterId == waiterId && o.Status == OrderStatus.Opened, cancellationToken);

    public async Task<IReadOnlyList<(DateTime FiredAt, DateTime ReadyAt)>> GetTicketTimesSinceAsync(
        DateTime sinceUtc,
        PreparationStation? stationType,
        CancellationToken cancellationToken = default)
    {
        var rows = await _context.OrderItems
            .AsNoTracking()
            .Where(i => i.FiredAt != null &&
                        i.ReadyAt != null &&
                        i.ReadyAt >= sinceUtc &&
                        (stationType == null || i.StationType == stationType))
            .Select(i => new { FiredAt = i.FiredAt!.Value, ReadyAt = i.ReadyAt!.Value })
            .ToListAsync(cancellationToken);

        return rows.Select(r => (r.FiredAt, r.ReadyAt)).ToList();
    }

    public async Task<IReadOnlyList<Order>> GetSettledAsync(DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken = default) =>
        await _context.Orders
            .AsNoTracking()
            .WithItems()
            .Include(o => o.Payments)
            .AsSplitQuery()
            .Where(o => o.Status == OrderStatus.Closed)
            // An order with nothing to pay has no payments; its last change is when it was closed.
            .Select(o => new { Order = o, SettledAt = o.Payments.Max(p => (DateTime?)p.PaidAt) ?? o.UpdatedAt ?? o.CreatedAt })
            .Where(x => x.SettledAt >= fromUtc && x.SettledAt < toUtc)
            .Select(x => x.Order)
            .ToListAsync(cancellationToken);

    // A cancelled order can't change any more, so its last change is when it was cancelled.
    public async Task<IReadOnlyList<Order>> GetCancelledAsync(DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken = default) =>
        await _context.Orders
            .AsNoTracking()
            .WithItems()
            .Where(o => o.Status == OrderStatus.Cancelled &&
                        (o.UpdatedAt ?? o.CreatedAt) >= fromUtc &&
                        (o.UpdatedAt ?? o.CreatedAt) < toUtc)
            .ToListAsync(cancellationToken);

    public void Add(Order order) => _context.Orders.Add(order);
}

file static class OrderQueries
{
    // Every query loads the items through here, so they come in the order they were added.
    public static IQueryable<Order> WithItems(this IQueryable<Order> orders) =>
        orders.Include(o => o.Items.OrderBy(i => i.LineNumber));
}
