using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using RestaurantOS.Application.Orders;
using RestaurantOS.Application.Receipts;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.IntegrationTests;

[Collection(ApiCollection.Name)]
public class PaymentTests : ApiTestBase
{
    public PaymentTests(ApiFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Pay_FullBillWithTip_OrderCanBeClosed()
    {
        var waiter = await LoginAsync(Waiter);
        var order = await ServedOrderAsync(waiter, await CreateDishAsync("Chakhokhbili"));

        var paid = await PayAsync(waiter, order.Id, new TakePaymentRequest(order.TotalAmount, null, PaymentMethod.Card, 2.50m, null));
        var closed = await PostAsync<OrderResponse>(waiter, $"/api/orders/{order.Id}/close");

        Assert.Equal(0m, paid.Balance);
        Assert.Equal(2.50m, paid.TipAmount);
        Assert.Equal(OrderStatus.Closed, closed.Status);
    }

    [Fact]
    public async Task Pay_ByItems_PaysExactlyThoseItems()
    {
        var waiter = await LoginAsync(Waiter);
        var order = await ServedOrderAsync(waiter, await CreateDishAsync("Lobio"), await CreateDrinkAsync("Natakhtari"));
        var dish = order.Items.Single(i => i.VatRate == VatRate.Reduced);

        var paid = await PayAsync(waiter, order.Id, new TakePaymentRequest(null, [dish.Id], PaymentMethod.Cash, 0m, null));

        Assert.Equal(dish.TotalPrice, paid.PaidAmount);
        Assert.Equal(paid.Payments.Single().Id, paid.Items.Single(i => i.Id == dish.Id).PaymentId);
    }

    [Fact]
    public async Task Pay_MoreThanBalance_Returns400()
    {
        var waiter = await LoginAsync(Waiter);
        var order = await ServedOrderAsync(waiter, await CreateDishAsync("Ajapsandali"));

        var response = await waiter.PostAsJsonAsync(
            $"/api/orders/{order.Id}/payments",
            new TakePaymentRequest(order.TotalAmount + 0.01m, null, PaymentMethod.Card, 0m, null),
            Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Close_BalanceStillOpen_Returns400()
    {
        var waiter = await LoginAsync(Waiter);
        var order = await ServedOrderAsync(waiter, await CreateDishAsync("Chashushuli"));
        await PayAsync(waiter, order.Id, new TakePaymentRequest(10m, null, PaymentMethod.Card, 0m, null));

        var response = await waiter.PostAsync($"/api/orders/{order.Id}/close", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("2.50", (await ReadAsync<ProblemDetails>(response)).Detail);
    }

    [Fact]
    public async Task Pay_AsKitchen_Returns403()
    {
        var order = await ServedOrderAsync(await LoginAsync(Waiter), await CreateDishAsync("Ostri"));
        var kitchen = await LoginAsync(Kitchen);

        var response = await kitchen.PostAsJsonAsync(
            $"/api/orders/{order.Id}/payments",
            new TakePaymentRequest(order.TotalAmount, null, PaymentMethod.Cash, 0m, null),
            Json);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Receipt_FoodAndDrink_HasVatLinePerRate()
    {
        var waiter = await LoginAsync(Waiter);
        var order = await ServedOrderAsync(waiter, await CreateDishAsync("Shkmeruli"), await CreateDrinkAsync("Lagidze"));

        var receipt = await waiter.GetFromJsonAsync<ReceiptResponse>($"/api/orders/{order.Id}/receipt", Json);

        Assert.Equal(
            [
                new ReceiptVatLine("A", 7m, 11.68m, 0.82m, 12.50m),
                new ReceiptVatLine("B", 19m, 3.36m, 0.64m, 4.00m)
            ],
            receipt!.Vat);
    }
}
