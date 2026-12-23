using System.Net.Http.Json;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using RestaurantOS.Application.Kitchen;
using RestaurantOS.Application.Orders;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.IntegrationTests;

[Collection(ApiCollection.Name)]
public class KitchenTests : ApiTestBase
{
    public KitchenTests(ApiFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Tickets_OrderSentTwice_SecondRoundIsItsOwnNewTicket()
    {
        var waiter = await LoginAsync(Waiter);
        var kitchen = await LoginAsync(Kitchen);
        var order = await SendRoundsAsync(waiter, "Chakapuli", "Ajapsandali");

        var tickets = await TicketsAsync(kitchen, order.Id);

        Assert.Equal([(1, false), (2, true)], tickets.Select(t => (t.RoundNumber, t.IsNew)));
        Assert.StartsWith("Ajapsandali", Assert.Single(tickets[1].Items).Name);
    }

    [Fact]
    public async Task Tickets_AddOnStarted_IsNoLongerNew()
    {
        var waiter = await LoginAsync(Waiter);
        var kitchen = await LoginAsync(Kitchen);
        var order = await SendRoundsAsync(waiter, "Chashushuli", "Lobio");
        await PostAsync<OrderResponse>(kitchen, $"/api/orders/{order.Id}/items/{order.Items[1].Id}/start");

        var tickets = await TicketsAsync(kitchen, order.Id);

        Assert.False(tickets.Single(t => t.RoundNumber == 2).IsNew);
    }

    [Fact]
    public async Task Tickets_EverythingServed_StaysOnThePassUntilTheOrderIsClosed()
    {
        var waiter = await LoginAsync(Waiter);
        var kitchen = await LoginAsync(Kitchen);
        var order = await SendRoundsAsync(waiter, "Chanakhi");
        await PostAsync<OrderResponse>(waiter, $"/api/orders/{order.Id}/items/{order.Items[0].Id}/serve");
        var served = await TicketsAsync(kitchen, order.Id);
        await PayAsync(waiter, order.Id, new TakePaymentRequest(order.TotalAmount, null, PaymentMethod.Card, 0m, null));

        await PostAsync<OrderResponse>(waiter, $"/api/orders/{order.Id}/close");

        Assert.Equal(OrderItemStatus.Served, Assert.Single(Assert.Single(served).Items).Status);
        Assert.Empty(await TicketsAsync(kitchen, order.Id));
    }

    [Fact]
    public async Task UndoReady_ReadyItem_IsInProgressAndTheFloorIsTold()
    {
        var waiter = await LoginAsync(Waiter);
        var kitchen = await LoginAsync(Kitchen);
        var order = await SendRoundsAsync(waiter, "Khinkali");
        var item = order.Items[0];
        await PostAsync<OrderResponse>(kitchen, $"/api/orders/{order.Id}/items/{item.Id}/ready");
        await using var floor = await ConnectAsync(waiter);
        var undone = new TaskCompletionSource<ItemEvent>();
        floor.On<ItemEvent>("ItemReadyUndone", undone.SetResult);

        order = await PostAsync<OrderResponse>(kitchen, $"/api/orders/{order.Id}/items/{item.Id}/undo-ready");

        Assert.Equal(OrderItemStatus.InProgress, order.Items[0].Status);
        Assert.Equal(new ItemEvent(order.Id, order.TableNumber, item.Name), await undone.Task.WaitAsync(TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public async Task UndoServe_ServedItem_IsReadyAgain()
    {
        var waiter = await LoginAsync(Waiter);
        var order = await ServedOrderAsync(waiter, await CreateDishAsync("Satsivi"));

        order = await PostAsync<OrderResponse>(waiter, $"/api/orders/{order.Id}/items/{order.Items[0].Id}/undo-serve");

        Assert.Equal(OrderItemStatus.Ready, order.Items[0].Status);
    }

    private sealed record ItemEvent(Guid OrderId, int? TableNumber, string ItemName);

    // The test server has no real socket, so the hub is reached through its handler.
    private async Task<HubConnection> ConnectAsync(HttpClient signedIn)
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(Factory.Server.BaseAddress, "hubs/kitchen"), options =>
            {
                options.Transports = HttpTransportType.LongPolling;
                options.HttpMessageHandlerFactory = _ => Factory.Server.CreateHandler();
                options.AccessTokenProvider = () => Task.FromResult(signedIn.DefaultRequestHeaders.Authorization!.Parameter);
            })
            .Build();

        await connection.StartAsync();
        return connection;
    }

    // One dish per round.
    private async Task<OrderResponse> SendRoundsAsync(HttpClient waiter, params string[] dishes)
    {
        var order = await OpenOrderAsync(waiter, (await CreateTableAsync()).Id);

        foreach (var name in dishes)
        {
            await AddItemAsync(waiter, order.Id, (await CreateDishAsync(name)).Id);
            order = await PostAsync<OrderResponse>(waiter, $"/api/orders/{order.Id}/send");
        }

        return order;
    }

    private static async Task<List<KitchenTicketResponse>> TicketsAsync(HttpClient kitchen, Guid orderId)
    {
        var tickets = await kitchen.GetFromJsonAsync<List<KitchenTicketResponse>>("/api/kitchen/tickets?type=Kitchen", Json);
        return tickets!.Where(t => t.OrderId == orderId).OrderBy(t => t.RoundNumber).ToList();
    }
}
