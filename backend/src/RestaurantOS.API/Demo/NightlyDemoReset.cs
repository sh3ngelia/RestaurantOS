using RestaurantOS.Infrastructure.Persistence;

namespace RestaurantOS.API.Demo;

public class NightlyDemoReset : BackgroundService
{
    private static readonly TimeZoneInfo Berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");
    private static readonly TimeSpan ResetAt = TimeSpan.FromHours(4);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<NightlyDemoReset> _logger;

    public NightlyDemoReset(IServiceScopeFactory scopeFactory, TimeProvider timeProvider, ILogger<NightlyDemoReset> logger)
    {
        _scopeFactory = scopeFactory;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var now = _timeProvider.GetUtcNow();
            await Task.Delay(NextResetUtc(now) - now, _timeProvider, stoppingToken);

            try
            {
                using var scope = _scopeFactory.CreateScope();
                await scope.ServiceProvider.GetRequiredService<DemoDataReset>().ResetAsync(stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // A failed reset must not stop the app; the next night tries again.
                _logger.LogError(exception, "Nightly demo reset failed.");
            }
        }
    }

    private static DateTimeOffset NextResetUtc(DateTimeOffset nowUtc)
    {
        var today = TimeZoneInfo.ConvertTime(nowUtc, Berlin).Date;
        var next = BerlinToUtc(today + ResetAt);

        return next > nowUtc ? next : BerlinToUtc(today.AddDays(1) + ResetAt);
    }

    private static DateTimeOffset BerlinToUtc(DateTime berlinTime) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(berlinTime, DateTimeKind.Unspecified), Berlin);
}
