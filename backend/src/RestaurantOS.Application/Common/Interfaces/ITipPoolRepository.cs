using RestaurantOS.Domain.Entities;

namespace RestaurantOS.Application.Common.Interfaces;

public interface ITipPoolRepository
{
    Task<TipPool> GetAsync(CancellationToken cancellationToken = default);
}
