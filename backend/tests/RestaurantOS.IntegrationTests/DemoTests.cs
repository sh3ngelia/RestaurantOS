using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RestaurantOS.Application.Authentication;
using RestaurantOS.Application.Common;
using RestaurantOS.Application.Reports;
using RestaurantOS.Application.Staff;
using RestaurantOS.Application.Tables;
using RestaurantOS.Domain.Enums;
using RestaurantOS.Infrastructure.Persistence;

namespace RestaurantOS.IntegrationTests;

[Collection(ApiCollection.Name)]
public class DemoTests : ApiTestBase
{
    private static readonly Dictionary<string, int> SeededRows = new()
    {
        ["Users"] = 7,
        ["Stations"] = 6,
        ["MenuCategories"] = 5,
        ["MenuItems"] = 22,
        ["OptionGroups"] = 3,
        ["MenuOptions"] = 12,
        ["MenuItemOptionGroups"] = 9,
        ["Tables"] = 8,
        ["TipPools"] = 1
    };

    // Today's part of the order history grows with the time of day, so these are checked by date instead.
    private static readonly string[] HistoryTables = ["Orders", "OrderItems", "Payments", "TipDistributions", "TipDistributionLines"];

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

        Assert.Equal(SeededRows, await CountSeededRowsAsync(Factory.Demo));
    }

    [Fact]
    public async Task Startup_InDemoMode_ResetsData()
    {
        var manager = await LoginAsync(Factory.Demo, Manager);
        await PostAsync<TableResponse>(manager, "/api/tables", new CreateTableRequest(Factory.NextTableNumber(), 4));

        await using var restarted = Factory.CreateDemo();

        Assert.Equal(SeededRows, await CountSeededRowsAsync(restarted));
    }

    [Fact]
    public async Task DailyReport_AfterDemoReset_HasOrdersExceptOnMondays()
    {
        var manager = await LoginAsync(Factory.Demo, Manager);
        var today = DateOnly.FromDateTime(RestaurantClock.Today(TimeProvider.System));
        var lastWeek = Enumerable.Range(1, 7).Select(days => today.AddDays(-days)).ToList();

        var open = await DailyReportAsync(manager, lastWeek.First(day => day.DayOfWeek != DayOfWeek.Monday));
        var monday = await DailyReportAsync(manager, lastWeek.Single(day => day.DayOfWeek == DayOfWeek.Monday));

        Assert.True(open.ClosedOrders > 0);
        Assert.NotEmpty(open.Vat);
        Assert.Equal(0, monday.ClosedOrders);
    }

    [Fact]
    public async Task History_AfterDemoReset_HasSteaksWithDonenessAndASideFromAnotherStation()
    {
        using var scope = Factory.Demo.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<RestaurantDbContext>();

        var items = await db.OrderItems.AsNoTracking().ToListAsync();

        var dishes = items.ToDictionary(i => i.Id);
        Assert.Contains(items, i => i.Options.Any(o => o.IsVariant) && i.Options.Any(o => o.Surcharge > 0));
        Assert.Contains(items, i => i.ParentItemId is { } dishId && dishes[dishId].StationId != i.StationId);
    }

    [Fact]
    public async Task DailyReport_AfterDemoReset_SomePastDaysHaveSavedTips()
    {
        var manager = await LoginAsync(Factory.Demo, Manager);
        var today = DateOnly.FromDateTime(RestaurantClock.Today(TimeProvider.System));

        var saved = new List<TipDistributionResponse>();
        foreach (var daysAgo in Enumerable.Range(1, 7))
        {
            var report = await DailyReportAsync(manager, today.AddDays(-daysAgo));
            if (report.TipDistribution.Saved is not null)
                saved.Add(report.TipDistribution);
        }

        Assert.InRange(saved.Count, 3, 5);
        Assert.All(saved, tips => Assert.Equal(0m, tips.Undistributed));
        Assert.Contains(saved, tips => tips.Staff.Any(s => s.EditedByHand));
        Assert.Contains(saved, tips => tips.Staff.All(s => !s.EditedByHand));
    }

    [Theory]
    [InlineData("profile")]
    [InlineData("role")]
    [InlineData("deactivate")]
    [InlineData("reset-password")]
    public async Task ChangeStaff_SeededAccountInDemoMode_Returns403(string change)
    {
        var manager = await LoginAsync(Factory.Demo, Manager);
        var staff = await manager.GetFromJsonAsync<List<StaffResponse>>("/api/staff", Json);

        var response = await ChangeStaffAsync(manager, staff!.Single(member => member.Email == Host), change);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("Not available in the demo", (await ReadAsync<ProblemDetails>(response)).Detail);
    }

    [Theory]
    [InlineData("profile")]
    [InlineData("role")]
    [InlineData("deactivate")]
    [InlineData("reset-password")]
    public async Task ChangeStaff_CreatedByVisitorInDemoMode_Succeeds(string change)
    {
        var manager = await LoginAsync(Factory.Demo, Manager);
        var email = $"visitor-{Guid.NewGuid():N}@test.local";
        var created = await PostAsync<StaffResponse>(manager, "/api/staff", new CreateStaffRequest("Visitor", "Waiter", email, "visitor-password-1", UserRole.Waiter));

        var response = await ChangeStaffAsync(manager, created, change);

        Assert.True(response.IsSuccessStatusCode, $"{change} returned {(int)response.StatusCode}");
    }

    private static Task<HttpResponseMessage> ChangeStaffAsync(HttpClient manager, StaffResponse member, string change) => change switch
    {
        "profile" => manager.PutAsJsonAsync($"/api/staff/{member.Id}", new UpdateStaffProfileRequest(member.FirstName, member.LastName, $"changed-{member.Email}"), Json),
        "role" => manager.PatchAsJsonAsync($"/api/staff/{member.Id}/role", new ChangeRoleRequest(UserRole.Bar), Json),
        "deactivate" => manager.PostAsync($"/api/staff/{member.Id}/deactivate", null),
        "reset-password" => manager.PostAsJsonAsync($"/api/staff/{member.Id}/reset-password", new ResetPasswordRequest("changed-password-1"), Json),
        _ => throw new ArgumentOutOfRangeException(nameof(change))
    };

    private static async Task<DailyReportResponse> DailyReportAsync(HttpClient client, DateOnly day) =>
        (await client.GetFromJsonAsync<DailyReportResponse>($"/api/reports/daily?date={day:yyyy-MM-dd}", Json))!;

    private static async Task<Dictionary<string, int>> CountSeededRowsAsync(WebApplicationFactory<Program> demo)
    {
        using var scope = demo.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<RestaurantDbContext>();
        var counts = new Dictionary<string, int>();

        foreach (var table in db.Model.GetEntityTypes().Select(type => type.GetTableName()).OfType<string>().Distinct().Except(HistoryTables))
        {
            var sql = $"SELECT count(*)::int AS \"Value\" FROM \"{table}\"";
            var count = await db.Database.SqlQueryRaw<int>(sql).SingleAsync();

            if (count > 0)
                counts[table] = count;
        }

        return counts;
    }
}
