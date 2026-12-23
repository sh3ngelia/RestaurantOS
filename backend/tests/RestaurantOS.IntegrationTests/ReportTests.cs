using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Time.Testing;
using RestaurantOS.Application.Orders;
using RestaurantOS.Application.Reports;
using RestaurantOS.Application.Staff;
using RestaurantOS.Application.Tables;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.IntegrationTests;

[Collection(ApiCollection.Name)]
public class ReportTests : ApiTestBase
{
    // Payments are taken on a day of their own, so checks from other tests don't count.
    private static readonly DateTimeOffset ReportDay = new(2031, 3, 12, 19, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset ChecksDay = new(2031, 3, 13, 19, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset RenamedDay = new(2031, 3, 14, 19, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset CancelledDay = new(2031, 3, 15, 19, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset SavedTipsDay = new(2031, 3, 17, 19, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset EditedTipsDay = new(2031, 3, 18, 19, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset WrongTipsDay = new(2031, 3, 19, 19, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset ReopenedTipsDay = new(2031, 3, 20, 19, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset LateTipsDay = new(2031, 3, 21, 19, 0, 0, TimeSpan.Zero);

    public ReportTests(ApiFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Daily_TwoSettledChecks_TotalsAndTipDistribution()
    {
        var waiter = await LoginAsync(Waiter);
        var cashier = await LoginAsync(Factory.WithClock(new FakeTimeProvider(ReportDay)), Waiter);
        var dinner = await ServedOrderAsync(waiter, await CreateDishAsync("Mtsvadi"));
        var drinks = await ServedOrderAsync(waiter, await CreateDrinkAsync("Chacha"));
        await PayAsync(cashier, dinner.Id, new TakePaymentRequest(12.50m, null, PaymentMethod.Card, 7.50m, null));
        await PayAsync(cashier, drinks.Id, new TakePaymentRequest(4.00m, null, PaymentMethod.Cash, 2.50m, 10m));
        await PostAsync<OrderResponse>(waiter, $"/api/orders/{dinner.Id}/close");
        await PostAsync<OrderResponse>(waiter, $"/api/orders/{drinks.Id}/close");
        var worked = await StaffIdsAsync(Waiter, Host, Kitchen, Bar);
        var accountant = await LoginAsync(Accountant);

        var report = await accountant.GetFromJsonAsync<DailyReportResponse>(
            $"/api/reports/daily?date=2031-03-12&{string.Join("&", worked.Select(id => $"worked={id}"))}",
            Json);

        Assert.Equal(2, report!.ClosedOrders);
        Assert.Equal(16.50m, report.GrossSales);
        Assert.Equal(10.00m, report.TipTotal);
        Assert.Equal(
            new Dictionary<string, decimal>
            {
                ["Lukas Weber"] = 3.00m,
                ["Sara Hoffmann"] = 3.00m,
                ["Mia Schulz"] = 3.00m,
                ["Tom Becker"] = 1.00m
            },
            report.TipDistribution.Staff.Where(s => s.Amount > 0).ToDictionary(s => s.FullName, s => s.Amount));
    }

    [Fact]
    public async Task Daily_TwoChecks_ListedNewestFirstWithHowEachWasPaid()
    {
        var waiter = await LoginAsync(Waiter);
        var clock = new FakeTimeProvider(ChecksDay);
        var cashier = await LoginAsync(Factory.WithClock(clock), Waiter);
        var split = await ServedOrderAsync(waiter, await CreateDishAsync("Ojakhuri"));
        var card = await ServedOrderAsync(waiter, await CreateDrinkAsync("Lagidze"));
        await PayAsync(cashier, split.Id, new TakePaymentRequest(6.25m, null, PaymentMethod.Cash, 0m, null));
        await PayAsync(cashier, split.Id, new TakePaymentRequest(6.25m, null, PaymentMethod.Card, 1m, null));
        clock.Advance(TimeSpan.FromHours(1));
        await PayAsync(cashier, card.Id, new TakePaymentRequest(4.00m, null, PaymentMethod.Card, 0m, null));
        await PostAsync<OrderResponse>(waiter, $"/api/orders/{split.Id}/close");
        await PostAsync<OrderResponse>(waiter, $"/api/orders/{card.Id}/close");
        var accountant = await LoginAsync(Accountant);

        var report = await accountant.GetFromJsonAsync<DailyReportResponse>("/api/reports/daily?date=2031-03-13", Json);

        Assert.Equal(
            [(card.OrderNumber, CheckPayment.Card, 0m), (split.OrderNumber, CheckPayment.Split, 1m)],
            report!.Checks.Select(c => (c.OrderNumber, c.PaidBy!.Value, c.Tip)));
    }

    [Fact]
    public async Task Daily_WaiterRenamedAndTableRenumberedAfterClosing_CheckShowsSavedValues()
    {
        var manager = await LoginAsync(Manager);
        var email = $"waiter-{Guid.NewGuid():N}@test.local";
        var member = await PostAsync<StaffResponse>(manager, "/api/staff", new CreateStaffRequest("Nino", "Beridze", email, "fake-waiter-1", UserRole.Waiter));
        var waiter = await LoginAsync(email, "fake-waiter-1");
        var cashier = await LoginAsync(Factory.WithClock(new FakeTimeProvider(RenamedDay)), email, "fake-waiter-1");
        var order = await ServedOrderAsync(waiter, await CreateDishAsync("Kharcho"));
        await PayAsync(cashier, order.Id, new TakePaymentRequest(12.50m, null, PaymentMethod.Card, 0m, null));
        await PostAsync<OrderResponse>(waiter, $"/api/orders/{order.Id}/close");
        (await manager.PutAsJsonAsync($"/api/staff/{member.Id}", new UpdateStaffProfileRequest("Nina", "Lomidze", email), Json)).EnsureSuccessStatusCode();
        (await manager.PutAsJsonAsync($"/api/tables/{order.TableId}", new UpdateTableRequest(Factory.NextTableNumber(), 4), Json)).EnsureSuccessStatusCode();

        var report = await manager.GetFromJsonAsync<DailyReportResponse>("/api/reports/daily?date=2031-03-14", Json);

        var check = Assert.Single(report!.Checks);
        Assert.Equal((order.TableNumber, "Nino Beridze"), (check.TableNumber, check.WaiterName));
    }

    [Theory]
    [InlineData("cancel", CheckStatus.Cancelled)]
    [InlineData("void", CheckStatus.Voided)]
    public async Task Daily_WaiterRenamedAndTableRenumberedAfterCancelOrVoid_CheckShowsSavedValues(string action, CheckStatus status)
    {
        var admin = await LoginAsync(Manager);
        var email = $"waiter-{Guid.NewGuid():N}@test.local";
        var member = await PostAsync<StaffResponse>(admin, "/api/staff", new CreateStaffRequest("Nino", "Beridze", email, "fake-waiter-1", UserRole.Waiter));
        var table = await CreateTableAsync();
        var order = await OpenOrderAsync(await LoginAsync(email, "fake-waiter-1"), table.Id);
        await AddItemAsync(admin, order.Id, (await CreateDishAsync("Chikhirtma")).Id);
        var manager = await LoginAsync(Factory.WithClock(new FakeTimeProvider(CancelledDay)), Manager);
        await PostAsync<OrderResponse>(manager, $"/api/orders/{order.Id}/{action}", action == "void" ? new VoidOrderRequest("Guests left") : null);
        (await admin.PutAsJsonAsync($"/api/staff/{member.Id}", new UpdateStaffProfileRequest("Nina", "Lomidze", email), Json)).EnsureSuccessStatusCode();
        (await admin.PutAsJsonAsync($"/api/tables/{table.Id}", new UpdateTableRequest(Factory.NextTableNumber(), 4), Json)).EnsureSuccessStatusCode();

        var report = await admin.GetFromJsonAsync<DailyReportResponse>("/api/reports/daily?date=2031-03-15", Json);

        var check = report!.Checks.Single(c => c.OrderId == order.Id);
        Assert.Equal((status, table.TableNumber, "Nino Beridze"), (check.Status, check.TableNumber, check.WaiterName));
    }

    [Fact]
    public async Task SaveTips_ProposalAsAccountant_ReportShowsSavedDistribution()
    {
        await TakeTipAsync(SavedTipsDay, 10.00m);
        var staff = await StaffIdsAsync(Waiter, Kitchen);
        var accountant = await LoginAsync(Factory.WithClock(new FakeTimeProvider(SavedTipsDay)), Accountant);

        await PostAsync<TipDistributionResponse>(accountant, "/api/reports/daily/2031-03-17/tips", Tips((staff[0], 6.67m), (staff[1], 3.33m)));

        var tips = (await accountant.GetFromJsonAsync<DailyReportResponse>("/api/reports/daily?date=2031-03-17", Json))!.TipDistribution;
        Assert.Equal(new TipDistributionSave("Clara Fischer", new DateTime(2031, 3, 17, 20, 0, 0)), tips.Saved);
        Assert.Equal(
            [("Lukas Weber", TipGroup.Service, 6.67m, false), ("Mia Schulz", TipGroup.Kitchen, 3.33m, false)],
            tips.Staff.Select(s => (s.FullName, s.Group, s.Amount, s.EditedByHand)));
    }

    [Fact]
    public async Task SaveTips_EditedByHand_OnlyManagerCanSave()
    {
        await TakeTipAsync(EditedTipsDay, 10.00m);
        var staff = await StaffIdsAsync(Waiter, Kitchen);
        var edited = Tips((staff[0], 5.00m), (staff[1], 5.00m));
        var accountant = await LoginAsync(Accountant);
        var manager = await LoginAsync(Manager);

        var refused = await accountant.PostAsJsonAsync("/api/reports/daily/2031-03-18/tips", edited, Json);
        var saved = await PostAsync<TipDistributionResponse>(manager, "/api/reports/daily/2031-03-18/tips", edited);

        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.All(saved.Staff, s => Assert.True(s.EditedByHand));
    }

    [Fact]
    public async Task SaveTips_OneCentMissing_Returns400()
    {
        await TakeTipAsync(WrongTipsDay, 10.00m);
        var staff = await StaffIdsAsync(Waiter);
        var manager = await LoginAsync(Manager);

        var response = await manager.PostAsJsonAsync("/api/reports/daily/2031-03-19/tips", Tips((staff[0], 9.99m)), Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ReopenTips_SavedDay_ManagerCanSaveItAgain()
    {
        await TakeTipAsync(ReopenedTipsDay, 10.00m);
        var staff = await StaffIdsAsync(Waiter, Kitchen);
        var accountant = await LoginAsync(Accountant);
        var manager = await LoginAsync(Manager);
        const string url = "/api/reports/daily/2031-03-20/tips";
        await PostAsync<TipDistributionResponse>(accountant, url, Tips((staff[0], 10.00m)));

        var savedTwice = await manager.PostAsJsonAsync(url, Tips((staff[0], 10.00m)), Json);
        var reopenedByAccountant = await accountant.PostAsync($"{url}/reopen", null);
        (await manager.PostAsync($"{url}/reopen", null)).EnsureSuccessStatusCode();
        var savedAgain = await PostAsync<TipDistributionResponse>(manager, url, Tips((staff[1], 10.00m)));

        Assert.Equal(HttpStatusCode.Conflict, savedTwice.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, reopenedByAccountant.StatusCode);
        Assert.Equal("Mia Schulz", Assert.Single(savedAgain.Staff).FullName);
    }

    [Fact]
    public async Task Daily_TipTakenAfterSaving_ShowsItAsUndistributed()
    {
        await TakeTipAsync(LateTipsDay, 10.00m);
        var staff = await StaffIdsAsync(Waiter);
        var manager = await LoginAsync(Manager);
        await PostAsync<TipDistributionResponse>(manager, "/api/reports/daily/2031-03-21/tips", Tips((staff[0], 10.00m)));
        await TakeTipAsync(LateTipsDay, 2.00m);

        var report = await manager.GetFromJsonAsync<DailyReportResponse>("/api/reports/daily?date=2031-03-21", Json);

        Assert.Equal((12.00m, 2.00m), (report!.TipDistribution.Total, report.TipDistribution.Undistributed));
    }

    [Fact]
    public async Task Daily_AsAccountant_Returns200()
    {
        var accountant = await LoginAsync(Accountant);

        var response = await accountant.GetAsync("/api/reports/daily");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static SaveTipDistributionRequest Tips(params (Guid UserId, decimal Amount)[] staff) =>
        new(staff.Select(s => new TipAmountRequest(s.UserId, s.Amount)).ToList());

    private async Task TakeTipAsync(DateTimeOffset day, decimal tip)
    {
        var waiter = await LoginAsync(Waiter);
        var cashier = await LoginAsync(Factory.WithClock(new FakeTimeProvider(day)), Waiter);
        var order = await ServedOrderAsync(waiter, await CreateDishAsync("Chakapuli"));
        await PayAsync(cashier, order.Id, new TakePaymentRequest(12.50m, null, PaymentMethod.Card, tip, null));
        await PostAsync<OrderResponse>(waiter, $"/api/orders/{order.Id}/close");
    }

    private async Task<List<Guid>> StaffIdsAsync(params string[] emails)
    {
        var manager = await LoginAsync(Manager);
        var staff = await manager.GetFromJsonAsync<List<StaffResponse>>("/api/staff", Json);
        return emails.Select(email => staff!.Single(s => s.Email == email).Id).ToList();
    }
}
