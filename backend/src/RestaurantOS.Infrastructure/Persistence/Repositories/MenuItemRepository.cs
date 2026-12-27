using Microsoft.EntityFrameworkCore;
using RestaurantOS.Application.Common.Interfaces;
using RestaurantOS.Domain.Entities;

namespace RestaurantOS.Infrastructure.Persistence.Repositories;

public class MenuItemRepository : IMenuItemRepository
{
    private readonly RestaurantDbContext _context;

    public MenuItemRepository(RestaurantDbContext context)
    {
        _context = context;
    }

    public async Task<MenuItem?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _context.MenuItems
            .Include(mi => mi.Category)
            .Include(mi => mi.Station)
            .WithOptionGroups()
            .FirstOrDefaultAsync(mi => mi.Id == id, cancellationToken);
    }

    public async Task<IReadOnlyList<MenuItem>> GetAllAsync(Guid? categoryId = null, CancellationToken cancellationToken = default)
    {
        var query = _context.MenuItems
            .AsNoTracking()
            .Include(mi => mi.Category)
            .Include(mi => mi.Station)
            .WithOptionGroups();

        if (categoryId.HasValue)
            query = query.Where(mi => mi.CategoryId == categoryId.Value);

        return await query
            .OrderBy(mi => mi.Category.DisplayOrder)
            .ThenBy(mi => mi.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<MenuItem>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        var idArray = ids.ToArray();
        return await _context.MenuItems
            .Include(mi => mi.Category)
            .Include(mi => mi.Station)
            .WithOptionGroups()
            .Where(mi => idArray.Contains(mi.Id))
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> ExistsByNameAsync(string name, Guid? excludeId = null, CancellationToken cancellationToken = default)
    {
        var trimmed = name.Trim();
        return await _context.MenuItems
            .AnyAsync(mi => mi.Name == trimmed && mi.Id != excludeId, cancellationToken);
    }

    public async Task<bool> AnyInCategoryAsync(Guid categoryId, CancellationToken cancellationToken = default)
    {
        return await _context.MenuItems
            .AnyAsync(mi => mi.CategoryId == categoryId, cancellationToken);
    }

    public async Task<int> CountByStationAsync(Guid stationId, CancellationToken cancellationToken = default) =>
    await _context.MenuItems.CountAsync(mi => mi.StationId == stationId, cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetUnavailableIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        var idArray = ids.ToArray();
        return await _context.MenuItems
            .Where(mi => idArray.Contains(mi.Id) && !mi.IsAvailable)
            .Select(mi => mi.Id)
            .ToListAsync(cancellationToken);
    }

    public void Add(MenuItem item)
    {
        _context.MenuItems.Add(item);
    }
}

internal static class MenuItemQueries
{
    // With the category and station of each side: an ordered side copies its VAT rate and station from them.
    public static IQueryable<MenuItem> WithOptionGroups(this IQueryable<MenuItem> items) =>
        items
            .Include(mi => mi.OptionGroups).ThenInclude(g => g.Options).ThenInclude(o => o.Side!.Category)
            .Include(mi => mi.OptionGroups).ThenInclude(g => g.Options).ThenInclude(o => o.Side!.Station)
            .AsSplitQuery();
}