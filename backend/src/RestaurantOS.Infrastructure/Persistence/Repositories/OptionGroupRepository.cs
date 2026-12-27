using Microsoft.EntityFrameworkCore;
using RestaurantOS.Application.Common.Interfaces;
using RestaurantOS.Domain.Entities;

namespace RestaurantOS.Infrastructure.Persistence.Repositories;

public class OptionGroupRepository : IOptionGroupRepository
{
    private readonly RestaurantDbContext _context;

    public OptionGroupRepository(RestaurantDbContext context)
    {
        _context = context;
    }

    public async Task<OptionGroup?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        await WithDetails().FirstOrDefaultAsync(g => g.Id == id, cancellationToken);

    public async Task<IReadOnlyList<OptionGroup>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await WithDetails()
            .AsNoTracking()
            .OrderBy(g => g.DisplayOrder)
            .ThenBy(g => g.Name)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<OptionGroup>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        var idArray = ids.ToArray();
        return await WithDetails().Where(g => idArray.Contains(g.Id)).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<string>> GetNamesOfferingAsync(IReadOnlyCollection<Guid> menuItemIds, CancellationToken cancellationToken = default)
    {
        var idArray = menuItemIds.ToArray();
        return await _context.OptionGroups
            .Where(g => g.Options.Any(o => o.SideId != null && idArray.Contains(o.SideId.Value)))
            .OrderBy(g => g.Name)
            .Select(g => g.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> ExistsByNameAsync(string name, Guid? excludeId = null, CancellationToken cancellationToken = default)
    {
        var trimmed = name.Trim();
        return await _context.OptionGroups.AnyAsync(g => g.Name == trimmed && g.Id != excludeId, cancellationToken);
    }

    public void Add(OptionGroup group) => _context.OptionGroups.Add(group);

    private IQueryable<OptionGroup> WithDetails() =>
        _context.OptionGroups
            .Include(g => g.Options).ThenInclude(o => o.Side!.Category)
            .Include(g => g.Options).ThenInclude(o => o.Side!.Station)
            .Include(g => g.MenuItems.OrderBy(i => i.Name))
            .AsSplitQuery();
}
