using System.Net.Http.Json;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using RestaurantOS.Application.Kitchen;
using RestaurantOS.Application.Menu;
using RestaurantOS.Application.Orders;
using RestaurantOS.Application.Stations;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.IntegrationTests;

[Collection(ApiCollection.Name)]
public class KitchenTests : ApiTestBase
{
    public KitchenTests(ApiFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Tickets_AddOnOnAnOpenTicket_IsOnTheSameTicketMarkedNew()
    {
        var waiter = await LoginAsync(Waiter);
        var kitchen = await LoginAsync(Kitchen);
        var order = await SendRoundsAsync(waiter, "Chakapuli", "Ajapsandali");

        var tickets = await TicketsAsync(kitchen, order.Id);

        var items = Assert.Single(tickets).Items;
        Assert.Equal([(1, false), (2, true)], items.Select(i => (i.RoundNumber, i.IsNew)));
        Assert.True(items[0].SentAt < items[1].SentAt);
    }

    [Fact]
    public async Task Tickets_AddOnOnAnOpenTicket_KeepsItsPlace()
    {
        var waiter = await LoginAsync(Waiter);
        var kitchen = await LoginAsync(Kitchen);
        var first = await SendRoundsAsync(waiter, "Chakapuli");
        var second = await SendRoundsAsync(waiter, "Ostri");

        await SendAddOnAsync(waiter, first.Id, "Mchadi");

        Assert.Equal([first.Id, second.Id], await TicketOrderAsync(kitchen, first.Items[0].StationId, first.Id, second.Id));
    }

    [Fact]
    public async Task Tickets_FirstRoundReadyAfterTheAddOn_KeepsItsPlace()
    {
        var waiter = await LoginAsync(Waiter);
        var kitchen = await LoginAsync(Kitchen);
        var first = await SendRoundsAsync(waiter, "Chakapuli");
        var second = await SendRoundsAsync(waiter, "Ostri");
        await SendAddOnAsync(waiter, first.Id, "Mchadi");

        await PostAsync<OrderResponse>(kitchen, $"/api/orders/{first.Id}/items/{first.Items[0].Id}/ready");

        Assert.Equal([first.Id, second.Id], await TicketOrderAsync(kitchen, first.Items[0].StationId, first.Id, second.Id));
    }

    [Fact]
    public async Task Tickets_AddOnOnAFinishedTicket_IsOpenAgainBehindTheOthers()
    {
        var waiter = await LoginAsync(Waiter);
        var kitchen = await LoginAsync(Kitchen);
        var first = await SendRoundsAsync(waiter, "Chakapuli");
        var second = await SendRoundsAsync(waiter, "Ostri");
        await PostAsync<OrderResponse>(kitchen, $"/api/orders/{first.Id}/items/{first.Items[0].Id}/ready");

        await SendAddOnAsync(waiter, first.Id, "Mchadi");

        var station = first.Items[0].StationId;
        var ticket = Assert.Single(await StationTicketsAsync(kitchen, station, first.Id));
        Assert.Equal([OrderItemStatus.Ready, OrderItemStatus.Pending], ticket.Items.Select(i => i.Status));
        Assert.Equal(ticket.Items[1].FiredAt, ticket.FiredAt);
        Assert.Equal([second.Id, first.Id], await TicketOrderAsync(kitchen, station, first.Id, second.Id));
    }

    [Fact]
    public async Task Tickets_OnlyDrinksInTheFirstRound_FoodIsNotNewInTheKitchen()
    {
        var waiter = await LoginAsync(Waiter);
        var order = await SendRoundAsync(waiter, (await CreateDrinkAsync("Tarkhuna"), Course.Course1));

        await SendAddOnAsync(waiter, order.Id, "Chakapuli");

        var ticket = Assert.Single(await TicketsAsync(await LoginAsync(Kitchen), order.Id));
        Assert.False(Assert.Single(ticket.Items).IsNew);
    }

    [Fact]
    public async Task Tickets_AddOnStarted_IsNoLongerNew()
    {
        var waiter = await LoginAsync(Waiter);
        var kitchen = await LoginAsync(Kitchen);
        var order = await SendRoundsAsync(waiter, "Chashushuli", "Lobio");
        await PostAsync<OrderResponse>(kitchen, $"/api/orders/{order.Id}/items/{order.Items[1].Id}/start");

        var tickets = await TicketsAsync(kitchen, order.Id);

        Assert.False(Assert.Single(tickets).Items.Single(i => i.RoundNumber == 2).IsNew);
    }

    [Fact]
    public async Task Tickets_IdenticalItems_ShareOneLine()
    {
        var waiter = await LoginAsync(Waiter);
        var dish = await CreateDishAsync("Badrijani");
        var order = await SendRoundAsync(waiter, (dish, Course.Course1), (dish, Course.Course1));

        var ticket = Assert.Single(await TicketsAsync(await LoginAsync(Kitchen), order.Id));

        var line = Assert.Single(ticket.Items);
        Assert.Equal(2, line.Quantity);
        Assert.Equal(order.Items.Select(i => i.Id).Order(), line.ItemIds.Order());
    }

    [Theory]
    [InlineData("notes")]
    [InlineData("seat")]
    [InlineData("course")]
    [InlineData("allergens")]
    [InlineData("status")]
    [InlineData("round")]
    public async Task Tickets_SameDishWithADifference_KeepsItsOwnLine(string difference)
    {
        var manager = await LoginAsync(Manager);
        var dish = await CreateDishAsync("Badrijani");
        var order = await OpenOrderAsync(manager, (await CreateTableAsync()).Id);
        var itemsUrl = $"/api/orders/{order.Id}/items";
        await PostAsync<OrderResponse>(manager, itemsUrl, new AddOrderItemRequest(dish.Id, 1, Course.Course1, null, null));
        if (difference == "round")
            await PostAsync<OrderResponse>(manager, $"/api/orders/{order.Id}/send");
        if (difference == "allergens")
            (await manager.PutAsJsonAsync($"/api/menu/items/{dish.Id}", WithAllergens(dish, Allergen.Nuts), Json)).EnsureSuccessStatusCode();

        await PostAsync<OrderResponse>(manager, itemsUrl, new AddOrderItemRequest(
            dish.Id,
            1,
            difference == "course" ? Course.Course2 : Course.Course1,
            difference == "notes" ? "No nuts" : null,
            difference == "seat" ? 3 : null));
        order = await PostAsync<OrderResponse>(manager, $"/api/orders/{order.Id}/send");
        if (difference == "status")
            await PostAsync<OrderResponse>(manager, $"{itemsUrl}/{order.Items[0].Id}/start");

        var ticket = Assert.Single(await TicketsAsync(manager, order.Id));

        Assert.Equal([1, 1], ticket.Items.Select(i => i.Quantity));
    }

    [Fact]
    public async Task StationTickets_NextCourseAtAnotherStation_IsTheOneForTheWholeOrder()
    {
        var waiter = await LoginAsync(Waiter);
        var starter = await CreateDishAsync("Pkhali");
        var main = await CreateDishAsync("Mtsvadi", (await CreateKitchenStationAsync()).Id);
        var dessert = await CreateDishAsync("Churchkhela");
        var order = await SendRoundAsync(waiter, (starter, Course.Course1), (main, Course.Course2), (dessert, Course.Course3));

        var ticket = Assert.Single(await StationTicketsAsync(await LoginAsync(Kitchen), starter.StationId, order.Id));

        Assert.Equal((Course.Course1, Course.Course2), (ticket.CurrentCourse, ticket.NextCourse));
        Assert.DoesNotContain(ticket.Items, i => i.Course == Course.Course2);
    }

    [Fact]
    public async Task Tickets_CourseFiredLater_HasALaterTimeThanWhenItWasSent()
    {
        var waiter = await LoginAsync(Waiter);
        var kitchen = await LoginAsync(Kitchen);
        var starter = await CreateDishAsync("Pkhali");
        var main = await CreateDishAsync("Shkmeruli");
        var order = await SendRoundAsync(waiter, (starter, Course.Course1), (main, Course.Course2));

        await PostAsync<OrderResponse>(kitchen, $"/api/orders/{order.Id}/fire-next");

        var items = Assert.Single(await TicketsAsync(kitchen, order.Id)).Items;
        Assert.Equal(items[0].SentAt, items[0].FiredAt);
        Assert.True(items[1].FiredAt > items[1].SentAt);
    }

    [Fact]
    public async Task Tickets_NameTheWaiterOfTheOrder()
    {
        var order = await SendRoundsAsync(await LoginAsync(Waiter), "Lobiani");

        var ticket = Assert.Single(await TicketsAsync(await LoginAsync(Kitchen), order.Id));

        Assert.Equal("Lukas Weber", ticket.WaiterName);
    }

    [Fact]
    public async Task Bump_ItemsOnHold_StayOnHold()
    {
        var waiter = await LoginAsync(Waiter);
        var kitchen = await LoginAsync(Kitchen);
        var starter = await CreateDishAsync("Pkhali");
        var main = await CreateDishAsync("Shkmeruli");
        var order = await SendRoundAsync(waiter, (starter, Course.Course1), (main, Course.Course2));

        order = await PostAsync<OrderResponse>(
            kitchen,
            $"/api/orders/{order.Id}/items/ready",
            new MarkItemsReadyRequest(order.Items.Select(i => i.Id).ToList()));

        Assert.Equal([OrderItemStatus.Ready, OrderItemStatus.Held], order.Items.Select(i => i.Status));
    }

    [Fact]
    public async Task Bump_IdenticalItems_TellsTheFloorOnce()
    {
        var waiter = await LoginAsync(Waiter);
        var kitchen = await LoginAsync(Kitchen);
        var dish = await CreateDishAsync("Badrijani");
        var other = await CreateDishAsync("Tolma");
        var order = await SendRoundAsync(waiter, (dish, Course.Course1), (dish, Course.Course1), (other, Course.Course1));
        await using var floor = await ConnectAsync(waiter);
        var told = new List<string>();
        var allArrived = new TaskCompletionSource();
        floor.On<ItemEvent>("ItemReady", e => told.Add(e.ItemName));
        floor.On<ItemEvent>("ItemReadyUndone", _ => allArrived.SetResult());

        await PostAsync<OrderResponse>(
            kitchen,
            $"/api/orders/{order.Id}/items/ready",
            new MarkItemsReadyRequest(order.Items.Select(i => i.Id).ToList()));
        // Messages arrive in the order they were sent, so after this one no more are on their way.
        await ItemActionAsync(kitchen, order, other, "undo-ready");
        await allArrived.Task.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal([dish.Name, other.Name], told.Order());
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

    private async Task<StationResponse> CreateKitchenStationAsync() =>
        await PostAsync<StationResponse>(
            await LoginAsync(Manager),
            "/api/stations",
            new CreateStationRequest($"Grill {Guid.NewGuid().ToString("N")[..6]}", PreparationStation.Kitchen, false, 50));

    // One dish per round.
    private async Task<OrderResponse> SendRoundsAsync(HttpClient waiter, params string[] dishes)
    {
        var order = await OpenOrderAsync(waiter, (await CreateTableAsync()).Id);

        foreach (var name in dishes)
            order = await SendAddOnAsync(waiter, order.Id, name);

        return order;
    }

    private async Task<OrderResponse> SendAddOnAsync(HttpClient waiter, Guid orderId, string dish)
    {
        await AddItemAsync(waiter, orderId, (await CreateDishAsync(dish)).Id);
        return await PostAsync<OrderResponse>(waiter, $"/api/orders/{orderId}/send");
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

    private static UpdateMenuItemRequest WithAllergens(MenuItemResponse dish, params Allergen[] allergens) =>
        new(dish.Name, dish.Description, dish.Price, dish.CategoryId, dish.StationId, dish.PreparationTimeInMinutes, allergens);

    // The given orders in the order their tickets are shown.
    private static async Task<List<Guid>> TicketOrderAsync(HttpClient client, Guid stationId, params Guid[] orderIds)
    {
        var tickets = await client.GetFromJsonAsync<List<KitchenTicketResponse>>($"/api/kitchen/tickets?stationId={stationId}", Json);
        return tickets!.Select(t => t.OrderId).Where(orderIds.Contains).ToList();
    }

    private static Task<List<KitchenTicketResponse>> TicketsAsync(HttpClient kitchen, Guid orderId) =>
        TicketsAsync(kitchen, "type=Kitchen", orderId);

    private static Task<List<KitchenTicketResponse>> StationTicketsAsync(HttpClient client, Guid stationId, Guid orderId) =>
        TicketsAsync(client, $"stationId={stationId}", orderId);

    private static async Task<List<KitchenTicketResponse>> TicketsAsync(HttpClient client, string screen, Guid orderId)
    {
        var tickets = await client.GetFromJsonAsync<List<KitchenTicketResponse>>($"/api/kitchen/tickets?{screen}", Json);
        return tickets!.Where(t => t.OrderId == orderId).ToList();
    }
}
