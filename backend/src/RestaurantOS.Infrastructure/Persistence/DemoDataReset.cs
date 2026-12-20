using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RestaurantOS.Domain.Entities;

namespace RestaurantOS.Infrastructure.Persistence;

public class DemoDataReset
{
    private readonly RestaurantDbContext _context;
    private readonly DatabaseSeeder _databaseSeeder;
    private readonly DemoDataSeeder _demoDataSeeder;
    private readonly DemoHistorySeeder _demoHistorySeeder;
    private readonly ILogger<DemoDataReset> _logger;

    public DemoDataReset(
        RestaurantDbContext context,
        DatabaseSeeder databaseSeeder,
        DemoDataSeeder demoDataSeeder,
        DemoHistorySeeder demoHistorySeeder,
        ILogger<DemoDataReset> logger)
    {
        _context = context;
        _databaseSeeder = databaseSeeder;
        _demoDataSeeder = demoDataSeeder;
        _demoHistorySeeder = demoHistorySeeder;
        _logger = logger;
    }

    public async Task ResetAsync(CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();

        // Only tables from the EF model, so __EFMigrationsHistory survives.
        var tables = _context.Model.GetEntityTypes()
            .Select(type => type.GetTableName())
            .OfType<string>()
            .Distinct()
            .Select(name => $"\"{name}\"");

        var truncate = $"TRUNCATE TABLE {string.Join(", ", tables)} CASCADE";

        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

        await _context.Database.ExecuteSqlRawAsync(truncate, cancellationToken);
        await _databaseSeeder.SeedAsync(cancellationToken);
        await _demoDataSeeder.SeedAsync(cancellationToken);

        // The truncate also removed the default tip shares the migration stored.
        _context.TipPools.Add(TipPool.WithDefaultShares());
        await _context.SaveChangesAsync(cancellationToken);
        var orders = await _demoHistorySeeder.SeedAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        _logger.LogInformation(
            "Demo data was reset in {Milliseconds} ms, with {Orders} orders over the last {Days} days.",
            stopwatch.ElapsedMilliseconds,
            orders,
            DemoHistorySeeder.Days);
    }
}
