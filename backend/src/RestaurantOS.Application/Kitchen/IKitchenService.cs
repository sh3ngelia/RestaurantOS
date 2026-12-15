using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Application.Kitchen;

public interface IKitchenService
{
    Task<IReadOnlyList<KitchenTicketResponse>> GetTicketsAsync(
        Guid? stationId,
        PreparationStation? stationType,
        CancellationToken cancellationToken = default);

    // stationType = null → all stations (Manager only)
    Task<KitchenStatsResponse> GetStatsAsync(
        PreparationStation? stationType,
        CancellationToken cancellationToken = default);
}