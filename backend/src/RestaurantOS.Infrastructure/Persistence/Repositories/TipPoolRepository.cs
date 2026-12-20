using Microsoft.EntityFrameworkCore;
using RestaurantOS.Application.Common.Interfaces;
using RestaurantOS.Domain.Entities;

namespace RestaurantOS.Infrastructure.Persistence.Repositories;

public class TipPoolRepository : ITipPoolRepository
{
    private readonly RestaurantDbContext _context;

    public TipPoolRepository(RestaurantDbContext context)
    {
        _context = context;
    }

    public async Task<TipPool> GetAsync(CancellationToken cancellationToken = default)
    {
        var pool = await _context.TipPools.FirstOrDefaultAsync(cancellationToken);
        if (pool is not null)
            return pool;

        // The migration stores the default shares; a database that lost that row starts from them again.
        pool = TipPool.WithDefaultShares();
        _context.TipPools.Add(pool);
        return pool;
    }
}
