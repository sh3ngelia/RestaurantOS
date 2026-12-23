using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using RestaurantOS.Application.Menu;
using RestaurantOS.Application.Orders;
using RestaurantOS.Application.Receipts;
using RestaurantOS.Application.Staff;
using RestaurantOS.Application.Tables;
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
    public async Task ClosedOrder_ChangesRejected_ReceiptStaysIdentical()
    {
        var waiter = await LoginAsync(Waiter);
        var dish = await CreateDishAsync("Chakapuli");
        var order = await ServedOrderAsync(waiter, dish);
        var itemId = order.Items.Single().Id;
        await PayAsync(waiter, order.Id, new TakePaymentRequest(12.50m, null, PaymentMethod.Cash, 1.50m, 20m));
        await PostAsync<OrderResponse>(waiter, $"/api/orders/{order.Id}/close");
        var receiptUrl = $"/api/orders/{order.Id}/receipt";
        var printed = await waiter.GetStringAsync(receiptUrl);

        HttpResponseMessage[] attempts =
        [
            await waiter.PostAsJsonAsync($"/api/orders/{order.Id}/items", new AddOrderItemRequest(dish.Id, 1, Course.Course2, null, null), Json),
            await waiter.PatchAsJsonAsync($"/api/orders/{order.Id}/items/{itemId}", new UpdateOrderItemQuantityRequest(3), Json),
            await waiter.DeleteAsync($"/api/orders/{order.Id}/items/{itemId}"),
            await waiter.PostAsync($"/api/orders/{order.Id}/items/{itemId}/cancel", null),
            await waiter.PostAsJsonAsync($"/api/orders/{order.Id}/payments", new TakePaymentRequest(1m, null, PaymentMethod.Card, 0m, null), Json),
            await waiter.PostAsJsonAsync($"/api/orders/{order.Id}/void", new VoidOrderRequest("Guests left"), Json)
        ];
        var manager = await LoginAsync(Manager);
        (await manager.PatchAsJsonAsync($"/api/menu/items/{dish.Id}/price", new ChangePriceRequest(99m), Json)).EnsureSuccessStatusCode();

        Assert.All(attempts, response => Assert.False(response.IsSuccessStatusCode, response.RequestMessage?.RequestUri?.ToString()));
        Assert.Equal(printed, await waiter.GetStringAsync(receiptUrl));
    }

    [Fact]
    public async Task ClosedOrder_WaiterRenamedAndTableRenumbered_ReceiptStaysIdentical()
    {
        var manager = await LoginAsync(Manager);
        var email = $"waiter-{Guid.NewGuid():N}@test.local";
        var member = await PostAsync<StaffResponse>(manager, "/api/staff", new CreateStaffRequest("Nino", "Beridze", email, "fake-waiter-1", UserRole.Waiter));
        var waiter = await LoginAsync(email, "fake-waiter-1");
        var order = await ServedOrderAsync(waiter, await CreateDishAsync("Elarji"));
        await PayAsync(waiter, order.Id, new TakePaymentRequest(12.50m, null, PaymentMethod.Card, 1m, null));
        await PostAsync<OrderResponse>(waiter, $"/api/orders/{order.Id}/close");
        var receiptUrl = $"/api/orders/{order.Id}/receipt";
        var printed = await manager.GetStringAsync(receiptUrl);

        (await manager.PutAsJsonAsync($"/api/staff/{member.Id}", new UpdateStaffProfileRequest("Nina", "Lomidze", email), Json)).EnsureSuccessStatusCode();
        (await manager.PutAsJsonAsync($"/api/tables/{order.TableId}", new UpdateTableRequest(Factory.NextTableNumber(), 4), Json)).EnsureSuccessStatusCode();

        Assert.Equal(printed, await manager.GetStringAsync(receiptUrl));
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
