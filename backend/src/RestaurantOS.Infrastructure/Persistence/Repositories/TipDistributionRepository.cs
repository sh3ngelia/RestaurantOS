using Microsoft.EntityFrameworkCore;
using RestaurantOS.Application.Common.Interfaces;
using RestaurantOS.Domain.Entities;

namespace RestaurantOS.Infrastructure.Persistence.Repositories;

public class TipDistributionRepository : ITipDistributionRepository
{
    private readonly RestaurantDbContext _context;

    public TipDistributionRepository(RestaurantDbContext context)
    {
        _context = context;
    }

    public async Task<TipDistribution?> GetByDateAsync(DateOnly date, CancellationToken cancellationToken = default) =>
        await _context.TipDistributions
            .Include(d => d.Lines)
            .FirstOrDefaultAsync(d => d.Date == date, cancellationToken);

    public void Add(TipDistribution distribution) => _context.TipDistributions.Add(distribution);
}
