namespace RestaurantOS.Application.Menu;

public interface IOptionGroupService
{
    Task<IReadOnlyList<OptionGroupResponse>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<OptionGroupResponse> CreateAsync(SaveOptionGroupRequest request, CancellationToken cancellationToken = default);
    Task<OptionGroupResponse> UpdateAsync(Guid id, SaveOptionGroupRequest request, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
