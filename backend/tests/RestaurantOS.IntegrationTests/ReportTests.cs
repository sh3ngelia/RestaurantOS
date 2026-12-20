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

    [Fact]
    public async Task Daily_AsAccountant_Returns200()
    {
        var accountant = await LoginAsync(Accountant);

        var response = await accountant.GetAsync("/api/reports/daily");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<List<Guid>> StaffIdsAsync(params string[] emails)
    {
        var manager = await LoginAsync(Manager);
        var staff = await manager.GetFromJsonAsync<List<StaffResponse>>("/api/staff", Json);
        return emails.Select(email => staff!.Single(s => s.Email == email).Id).ToList();
    }
}
