using RestaurantOS.Domain.Entities;

namespace RestaurantOS.Application.Common.Interfaces;

public interface ITipDistributionRepository
{
    Task<TipDistribution?> GetByDateAsync(DateOnly date, CancellationToken cancellationToken = default);
    void Add(TipDistribution distribution);
}
