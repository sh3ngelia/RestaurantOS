namespace RestaurantOS.Application.Tips;

public interface ITipPoolService
{
    Task<TipPoolResponse> GetAsync(CancellationToken cancellationToken = default);
    Task<TipPoolResponse> UpdateAsync(UpdateTipPoolRequest request, CancellationToken cancellationToken = default);
}
