using System.Net.Http.Json;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using RestaurantOS.Application.Kitchen;
using RestaurantOS.Application.Menu;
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
    public async Task StationTickets_ReadyServedAndCancelledItems_StayOnTheTicket()
    {
        var manager = await LoginAsync(Manager);
        var ready = await CreateDishAsync("Kubdari");
        var served = await CreateDishAsync("Tolma");
        var cancelled = await CreateDishAsync("Badrijani");
        var order = await SendRoundAsync(manager, (ready, Course.Course1), (served, Course.Course1), (cancelled, Course.Course1));
        await ItemActionAsync(manager, order, ready, "ready");
        await ItemActionAsync(manager, order, served, "serve");
        await ItemActionAsync(manager, order, cancelled, "cancel");

        var ticket = Assert.Single(await StationTicketsAsync(await LoginAsync(Kitchen), ready.StationId, order.Id));

        Assert.Equal(
            new Dictionary<string, OrderItemStatus>
            {
                [ready.Name] = OrderItemStatus.Ready,
                [served.Name] = OrderItemStatus.Served,
                [cancelled.Name] = OrderItemStatus.Cancelled
            },
            ticket.Items.ToDictionary(i => i.Name, i => i.Status));
    }

    [Fact]
    public async Task StationTickets_DrinkReady_StaysOnTheBarTicket()
    {
        var waiter = await LoginAsync(Waiter);
        var bar = await LoginAsync(Bar);
        var drink = await CreateDrinkAsync("Tarkhuna");
        var order = await SendRoundAsync(waiter, (drink, Course.Course1));
        await ItemActionAsync(bar, order, drink, "ready");

        var ticket = Assert.Single(await StationTicketsAsync(bar, drink.StationId, order.Id));

        Assert.Equal(OrderItemStatus.Ready, Assert.Single(ticket.Items).Status);
    }

    [Theory]
    [InlineData("serve", "close")]
    [InlineData("cancel", "cancel")]
    [InlineData("ready", "void")]
    public async Task StationTickets_OrderEnded_AreGone(string itemAction, string orderAction)
    {
        var manager = await LoginAsync(Manager);
        var dish = await CreateDishAsync("Kuchmachi");
        var order = await SendRoundAsync(manager, (dish, Course.Course1));
        await ItemActionAsync(manager, order, dish, itemAction);
        var whileOpen = await StationTicketsAsync(manager, dish.StationId, order.Id);
        if (orderAction == "close")
            await PayAsync(manager, order.Id, new TakePaymentRequest(order.TotalAmount, null, PaymentMethod.Card, 0m, null));

        await PostAsync<OrderResponse>(manager, $"/api/orders/{order.Id}/{orderAction}", orderAction == "void" ? new VoidOrderRequest("Guests left") : null);

        Assert.Single(whileOpen);
        Assert.Empty(await StationTicketsAsync(manager, dish.StationId, order.Id));
    }

    [Fact]
    public async Task StationTickets_FirstCourseReady_TimeCountsFromTheNextCourse()
    {
        var manager = await LoginAsync(Manager);
        var (order, _, second) = await FirstCourseReadyAsync(manager);

        var ticket = Assert.Single(await StationTicketsAsync(manager, second.StationId, order.Id));

        Assert.Equal(ticket.Items.Single(i => i.Name == second.Name).FiredAt, ticket.FiredAt);
    }

    [Fact]
    public async Task StationTickets_ReadyUndone_TimeCountsFromThatItemAgain()
    {
        var manager = await LoginAsync(Manager);
        var (order, first, _) = await FirstCourseReadyAsync(manager);
        await ItemActionAsync(manager, order, first, "undo-ready");

        var ticket = Assert.Single(await StationTicketsAsync(manager, first.StationId, order.Id));

        Assert.Equal(ticket.Items.Single(i => i.Name == first.Name).FiredAt, ticket.FiredAt);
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

    private async Task<OrderResponse> SendRoundAsync(HttpClient waiter, params (MenuItemResponse MenuItem, Course Course)[] items)
    {
        var order = await OpenOrderAsync(waiter, (await CreateTableAsync()).Id);

        foreach (var (menuItem, course) in items)
            await AddItemAsync(waiter, order.Id, menuItem.Id, course);

        return await PostAsync<OrderResponse>(waiter, $"/api/orders/{order.Id}/send");
    }

    private async Task<(OrderResponse Order, MenuItemResponse First, MenuItemResponse Second)> FirstCourseReadyAsync(HttpClient manager)
    {
        var first = await CreateDishAsync("Pkhali");
        var second = await CreateDishAsync("Shkmeruli");
        var order = await SendRoundAsync(manager, (first, Course.Course1), (second, Course.Course2));
        await ItemActionAsync(manager, order, first, "ready");
        order = await PostAsync<OrderResponse>(manager, $"/api/orders/{order.Id}/fire-next");
        return (order, first, second);
    }

    private static Task<OrderResponse> ItemActionAsync(HttpClient client, OrderResponse order, MenuItemResponse menuItem, string action) =>
        PostAsync<OrderResponse>(client, $"/api/orders/{order.Id}/items/{order.Items.Single(i => i.MenuItemId == menuItem.Id).Id}/{action}");

    private static Task<List<KitchenTicketResponse>> TicketsAsync(HttpClient kitchen, Guid orderId) =>
        TicketsAsync(kitchen, "type=Kitchen", orderId);

    private static Task<List<KitchenTicketResponse>> StationTicketsAsync(HttpClient client, Guid stationId, Guid orderId) =>
        TicketsAsync(client, $"stationId={stationId}", orderId);

    private static async Task<List<KitchenTicketResponse>> TicketsAsync(HttpClient client, string screen, Guid orderId)
    {
        var tickets = await client.GetFromJsonAsync<List<KitchenTicketResponse>>($"/api/kitchen/tickets?{screen}", Json);
        return tickets!.Where(t => t.OrderId == orderId).OrderBy(t => t.RoundNumber).ToList();
    }
}
