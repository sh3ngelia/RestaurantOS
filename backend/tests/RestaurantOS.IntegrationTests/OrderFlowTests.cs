using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using RestaurantOS.Application.Menu;
using RestaurantOS.Application.Orders;
using RestaurantOS.Application.Tables;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.IntegrationTests;

[Collection(ApiCollection.Name)]
public class OrderFlowTests : ApiTestBase
{
    public OrderFlowTests(ApiFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task FullService_OrderServedAndClosed_TableIsFreeAgain()
    {
        var table = await CreateTableAsync();
        var dish = await CreateDishAsync("Chakapuli");
        var waiter = await LoginAsync(Waiter);
        var kitchen = await LoginAsync(Kitchen);
        var order = await OpenOrderAsync(waiter, table.Id);
        var itemId = (await AddItemAsync(waiter, order.Id, dish.Id)).Items.Single().Id;

        await PostAsync<OrderResponse>(waiter, $"/api/orders/{order.Id}/send");
        await PostAsync<OrderResponse>(kitchen, $"/api/orders/{order.Id}/items/{itemId}/ready");
        await PostAsync<OrderResponse>(waiter, $"/api/orders/{order.Id}/items/{itemId}/serve");
        await PayAsync(waiter, order.Id, new TakePaymentRequest(dish.Price, null, PaymentMethod.Card, 0m, null));
        var closed = await PostAsync<OrderResponse>(waiter, $"/api/orders/{order.Id}/close");
        var freed = await PostAsync<TableResponse>(waiter, $"/api/tables/{table.Id}/free");

        Assert.Equal(OrderStatus.Closed, closed.Status);
        Assert.Equal(TableStatus.Available, freed.Status);
    }

    [Fact]
    public async Task SendRound_DishSoldOutAfterAdding_ReturnsProblemNamingDish()
    {
        var table = await CreateTableAsync();
        var dish = await CreateDishAsync("Elarji");
        var waiter = await LoginAsync(Waiter);
        var kitchen = await LoginAsync(Kitchen);
        var order = await OpenOrderAsync(waiter, table.Id);
        await AddItemAsync(waiter, order.Id, dish.Id);
        var soldOut = await kitchen.PatchAsJsonAsync($"/api/menu/items/{dish.Id}/availability", new SetAvailabilityRequest(false), Json);
        soldOut.EnsureSuccessStatusCode();

        var response = await waiter.PostAsync($"/api/orders/{order.Id}/send", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(dish.Name, (await ReadAsync<ProblemDetails>(response)).Detail);
    }

    [Fact]
    public async Task Void_OrderWithSentItem_CancelsOrderAndTableCanBeCleared()
    {
        var table = await CreateTableAsync();
        var dish = await CreateDishAsync("Kharcho");
        var waiter = await LoginAsync(Waiter);
        var manager = await LoginAsync(Manager);
        var order = await OpenOrderAsync(waiter, table.Id);
        await AddItemAsync(waiter, order.Id, dish.Id);
        await PostAsync<OrderResponse>(waiter, $"/api/orders/{order.Id}/send");

        var voided = await PostAsync<OrderResponse>(manager, $"/api/orders/{order.Id}/void", new VoidOrderRequest("Guests left"));
        var cleared = await waiter.PostAsync($"/api/tables/{table.Id}/free", null);

        Assert.Equal(OrderStatus.Cancelled, voided.Status);
        Assert.Equal(HttpStatusCode.OK, cleared.StatusCode);
    }
}
