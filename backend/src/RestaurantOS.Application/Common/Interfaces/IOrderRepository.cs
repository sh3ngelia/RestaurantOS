using RestaurantOS.Domain.Entities;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Application.Common.Interfaces;

public interface IOrderRepository
{
    Task<Order?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Order>> GetOpenAsync(
        Guid? tableId = null,
        CancellationToken cancellationToken = default);

    Task<bool> HasOpenOrderForTableAsync(
        Guid tableId, 
        CancellationToken cancellationToken = default);

    Task<int> CountCreatedSinceAsync(
        DateTime sinceUtc, 
        CancellationToken cancellationToken = default);

    // Open orders with at least one item sent to the station or type.
    Task<IReadOnlyList<Order>> GetWithKitchenItemsAsync(
     Guid? stationId,
     PreparationStation? stationType,
     CancellationToken cancellationToken = default);

    Task<int> CountOpenByWaiterAsync(
        Guid waiterId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<(DateTime FiredAt, DateTime ReadyAt)>> GetTicketTimesSinceAsync(
        DateTime sinceUtc,
        PreparationStation? stationType,
        CancellationToken cancellationToken = default);

    // Closed orders, by the time of their last payment.
    Task<IReadOnlyList<Order>> GetSettledAsync(
        DateTime fromUtc,
        DateTime toUtc,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Order>> GetCancelledAsync(
        DateTime fromUtc,
        DateTime toUtc,
        CancellationToken cancellationToken = default);

    void Add(Order order);
}