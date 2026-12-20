using FluentValidation;
using RestaurantOS.Application.Common.Interfaces;
using RestaurantOS.Domain.Entities;

namespace RestaurantOS.Application.Tips;

public class TipPoolService : ITipPoolService
{
    private readonly ITipPoolRepository _tipPoolRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IValidator<UpdateTipPoolRequest> _updateValidator;

    public TipPoolService(
        ITipPoolRepository tipPoolRepository,
        IUnitOfWork unitOfWork,
        IValidator<UpdateTipPoolRequest> updateValidator)
    {
        _tipPoolRepository = tipPoolRepository;
        _unitOfWork = unitOfWork;
        _updateValidator = updateValidator;
    }

    public async Task<TipPoolResponse> GetAsync(CancellationToken cancellationToken = default) =>
        ToResponse(await _tipPoolRepository.GetAsync(cancellationToken));

    public async Task<TipPoolResponse> UpdateAsync(UpdateTipPoolRequest request, CancellationToken cancellationToken = default)
    {
        await _updateValidator.ValidateAndThrowAsync(request, cancellationToken);

        var pool = await _tipPoolRepository.GetAsync(cancellationToken);
        pool.ChangeShares(request.ServicePercent, request.KitchenPercent, request.BarPercent);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return ToResponse(pool);
    }

    private static TipPoolResponse ToResponse(TipPool pool) =>
        new(pool.ServicePercent, pool.KitchenPercent, pool.BarPercent);
}
