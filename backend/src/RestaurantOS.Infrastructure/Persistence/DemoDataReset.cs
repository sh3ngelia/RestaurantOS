using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace RestaurantOS.Infrastructure.Persistence;

public class DemoDataReset
{
    private readonly RestaurantDbContext _context;
    private readonly DatabaseSeeder _databaseSeeder;
    private readonly DemoDataSeeder _demoDataSeeder;
    private readonly ILogger<DemoDataReset> _logger;

    public DemoDataReset(
        RestaurantDbContext context,
        DatabaseSeeder databaseSeeder,
        DemoDataSeeder demoDataSeeder,
        ILogger<DemoDataReset> logger)
    {
        _context = context;
        _databaseSeeder = databaseSeeder;
        _demoDataSeeder = demoDataSeeder;
        _logger = logger;
    }

    public async Task ResetAsync(CancellationToken cancellationToken = default)
    {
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

        await transaction.CommitAsync(cancellationToken);
        _logger.LogInformation("Demo data was reset.");
    }
}
