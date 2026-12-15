using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using RestaurantOS.Infrastructure.Persistence;
using Testcontainers.PostgreSql;

namespace RestaurantOS.IntegrationTests;

public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string ManagerEmail = "manager@test.local";
    public const string ManagerPassword = "fake-manager-password";
    public const string StaffPassword = "fake-staff-password";
    private const string JwtSecret = "fake-jwt-secret-for-integration-tests-only-0123456789";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16").Build();
    private int _lastTableNumber = 100;

    public int NextTableNumber() => Interlocked.Increment(ref _lastTableNumber);

    public WebApplicationFactory<Program> WithClock(FakeTimeProvider clock) =>
        WithWebHostBuilder(builder => builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(clock)));

    // UseSetting rather than ConfigureAppConfiguration: Program.cs reads these before the app is built.
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", _postgres.GetConnectionString());
        builder.UseSetting("JwtSettings:Secret", JwtSecret);
        builder.UseSetting("Seed:ManagerEmail", ManagerEmail);
        builder.UseSetting("Seed:ManagerPassword", ManagerPassword);
        builder.UseSetting("Seed:StaffPassword", StaffPassword);
    }

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        // Startup seeding needs the schema, so migrate before the first client starts the app.
        var options = new DbContextOptionsBuilder<RestaurantDbContext>()
            .UseNpgsql(_postgres.GetConnectionString())
            .Options;

        await using var db = new RestaurantDbContext(options);
        await db.Database.MigrateAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await DisposeAsync();
        await _postgres.DisposeAsync();
    }
}
