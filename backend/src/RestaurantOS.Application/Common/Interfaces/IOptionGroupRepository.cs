using RestaurantOS.Domain.Entities;

namespace RestaurantOS.Application.Common.Interfaces;

public interface IOptionGroupRepository
{
    Task<OptionGroup?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<OptionGroup>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<OptionGroup>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);

    // The groups that offer one of these menu items as a prepared side.
    Task<IReadOnlyList<string>> GetNamesOfferingAsync(IReadOnlyCollection<Guid> menuItemIds, CancellationToken cancellationToken = default);

    Task<bool> ExistsByNameAsync(string name, Guid? excludeId = null, CancellationToken cancellationToken = default);
    void Add(OptionGroup group);
}
