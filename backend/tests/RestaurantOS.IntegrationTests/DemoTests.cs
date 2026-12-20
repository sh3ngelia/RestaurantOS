using System.Net;
using System.Net.Http.Headers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RestaurantOS.Application.Authentication;
using RestaurantOS.Application.Tables;
using RestaurantOS.Infrastructure.Persistence;

namespace RestaurantOS.IntegrationTests;

[Collection(ApiCollection.Name)]
public class DemoTests : ApiTestBase
{
    private static readonly Dictionary<string, int> SeededRows = new()
    {
        ["Users"] = 6,
        ["Stations"] = 6,
        ["MenuCategories"] = 5,
        ["MenuItems"] = 16,
        ["Tables"] = 8
    };

    public DemoTests(ApiFactory factory) : base(factory)
    {
    }

    [Theory]
    [InlineData("Manager")]
    [InlineData("Host")]
    [InlineData("Waiter")]
    [InlineData("Kitchen")]
    [InlineData("Bar")]
    [InlineData("Accountant")]
    public async Task DemoSignIn_DemoModeOn_ReturnsTokenForRole(string role)
    {
        var client = Factory.Demo.CreateClient();

        var auth = await PostAsync<AuthResponse>(client, $"/api/auth/demo/{role}");

        Assert.False(string.IsNullOrWhiteSpace(auth.Token));
        Assert.Equal(role, auth.Role);
    }

    [Fact]
    public async Task DemoSignIn_DemoModeOff_Returns404()
    {
        var client = Factory.CreateClient();

        var response = await client.PostAsync("/api/auth/demo/Manager", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Reset_AfterChanges_LeavesExactlySeededData()
    {
        var manager = Factory.Demo.CreateClient();
        var auth = await PostAsync<AuthResponse>(manager, "/api/auth/demo/Manager");
        manager.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        await PostAsync<TableResponse>(manager, "/api/tables", new CreateTableRequest(Factory.NextTableNumber(), 4));

        using (var scope = Factory.Demo.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<DemoDataReset>().ResetAsync();

        Assert.Equal(SeededRows, await CountNonEmptyTablesAsync());
    }

    private async Task<Dictionary<string, int>> CountNonEmptyTablesAsync()
    {
        using var scope = Factory.Demo.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<RestaurantDbContext>();
        var counts = new Dictionary<string, int>();

        foreach (var table in db.Model.GetEntityTypes().Select(type => type.GetTableName()).OfType<string>().Distinct())
        {
            var sql = $"SELECT count(*)::int AS \"Value\" FROM \"{table}\"";
            var count = await db.Database.SqlQueryRaw<int>(sql).SingleAsync();

            if (count > 0)
                counts[table] = count;
        }

        return counts;
    }
}
