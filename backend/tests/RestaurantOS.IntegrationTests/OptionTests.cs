using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Time.Testing;
using RestaurantOS.Application.Kitchen;
using RestaurantOS.Application.Menu;
using RestaurantOS.Application.Orders;
using RestaurantOS.Application.Receipts;
using RestaurantOS.Application.Reports;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.IntegrationTests;

[Collection(ApiCollection.Name)]
public class OptionTests : ApiTestBase
{
    public OptionTests(ApiFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task AddItem_WithOptions_AnswersWithTheDishFollowedByItsSide()
    {
        var manager = await LoginAsync(Manager);
        var (steak, mash) = await CreateSteakAsync();

        var order = await OrderAsync(manager, steak, "Medium", "Pepper Sauce", mash.Name);

        Assert.Equal(["Medium", "Pepper Sauce"], order.Items[0].Options.Select(o => o.Name));
        Assert.Equal((order.Items[0].Id, mash.StationId, 2.50m), (order.Items[1].ParentItemId, order.Items[1].StationId, order.Items[1].TotalPrice));
        Assert.Equal(17.50m, order.TotalAmount);
    }

    [Fact]
    public async Task AddItem_RequiredOptionMissing_Returns400NamingTheGroup()
    {
        var manager = await LoginAsync(Manager);
        var (steak, _) = await CreateSteakAsync();
        var order = await OpenOrderAsync(manager, (await CreateTableAsync()).Id);

        var response = await manager.PostAsJsonAsync(
            $"/api/orders/{order.Id}/items", new AddOrderItemRequest(steak.Id, 1, Course.Course1, null, null), Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Doneness", (await ReadAsync<ProblemDetails>(response)).Detail);
    }

    [Fact]
    public async Task UpdateItem_OtherOptions_AreStillThereAfterReloading()
    {
        var manager = await LoginAsync(Manager);
        var (steak, mash) = await CreateSteakAsync();
        var order = await OrderAsync(manager, steak, "Medium", "Pepper Sauce", mash.Name);

        var response = await manager.PutAsJsonAsync(
            $"/api/orders/{order.Id}/items/{order.Items[0].Id}",
            new UpdateOrderItemRequest(2, Course.Course2, null, null, Pick(steak, "Rare", mash.Name)),
            Json);
        response.EnsureSuccessStatusCode();

        var saved = (await manager.GetFromJsonAsync<OrderResponse>($"/api/orders/{order.Id}", Json))!;
        Assert.Equal("Rare", Assert.Single(saved.Items[0].Options).Name);
        Assert.Equal([(steak.Name, 2), (mash.Name, 2)], saved.Items.Select(i => (i.Name, i.Quantity)));
    }

    [Fact]
    public async Task Send_SideSoldOutAfterAdding_Returns400NamingTheSide()
    {
        var manager = await LoginAsync(Manager);
        var (steak, mash) = await CreateSteakAsync();
        var order = await OrderAsync(manager, steak, "Medium", mash.Name);
        (await manager.PatchAsJsonAsync($"/api/menu/items/{mash.Id}/availability", new SetAvailabilityRequest(false), Json)).EnsureSuccessStatusCode();

        var response = await manager.PostAsync($"/api/orders/{order.Id}/send", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(mash.Name, (await ReadAsync<ProblemDetails>(response)).Detail);
    }

    [Fact]
    public async Task StationTickets_SideAtAnotherStation_EachStationSeesItsPart()
    {
        var manager = await LoginAsync(Manager);
        var (steak, mash) = await CreateSteakAsync();
        var order = await SendAsync(manager, await OrderAsync(manager, steak, ["Medium", mash.Name], notes: "Nut allergy"));

        var grill = Assert.Single(Assert.Single(await StationTicketsAsync(manager, steak.StationId, order.Id)).Items);
        var hot = Assert.Single(Assert.Single(await StationTicketsAsync(manager, mash.StationId, order.Id)).Items);

        Assert.Equal((steak.Name, "Medium", new KitchenSideResponse(mash.Name, mash.StationName)), (grill.Name, grill.Options.Single().Name, grill.Sides.Single()));
        Assert.Equal((mash.Name, "Nut allergy", new KitchenSideOfResponse(steak.Name, false)), (hot.Name, hot.Notes, hot.SideOf));
    }

    [Fact]
    public async Task PassTickets_DishWithSide_SideFollowsItsDishWithItsOwnStatus()
    {
        var manager = await LoginAsync(Manager);
        var (steak, mash) = await CreateSteakAsync();
        var order = await SendAsync(manager, await OrderAsync(manager, steak, "Medium", mash.Name));
        await ItemActionAsync(manager, order.Id, order.Items[1].Id, "ready");

        var ticket = Assert.Single(await TicketsAsync(manager, order.Id));

        Assert.Equal(
            [(steak.Name, OrderItemStatus.Pending, false), (mash.Name, OrderItemStatus.Ready, true)],
            ticket.Items.Select(i => (i.Name, i.Status, i.SideOf?.IsBelowDish ?? false)));
    }

    [Fact]
    public async Task PassTickets_SameDishAtDifferentStages_KeepsEachSideUnderItsOwnDish()
    {
        var manager = await LoginAsync(Manager);
        var (steak, mash) = await CreateSteakAsync();
        var order = await OrderAsync(manager, steak, "Medium", mash.Name);
        await AddAsync(manager, order.Id, steak, "Rare", mash.Name);
        await AddAsync(manager, order.Id, steak, "Medium", mash.Name);
        order = await SendAsync(manager, order);
        await ItemActionAsync(manager, order.Id, order.Items[1].Id, "ready");
        await ItemActionAsync(manager, order.Id, order.Items[4].Id, "ready");

        var ticket = Assert.Single(await TicketsAsync(manager, order.Id));

        Assert.Equal(
            [
                (steak.Name, OrderItemStatus.Pending), (mash.Name, OrderItemStatus.Ready),
                (steak.Name, OrderItemStatus.Pending), (mash.Name, OrderItemStatus.Pending),
                (steak.Name, OrderItemStatus.Ready), (mash.Name, OrderItemStatus.Pending),
            ],
            ticket.Items.Select(i => (i.Name, i.Status)));
    }

    [Fact]
    public async Task PassTickets_SideFromTheBar_IsShownWithItsDish()
    {
        var manager = await LoginAsync(Manager);
        var (steak, wine) = await CreateSteakAsync(await CreateDrinkAsync("Saperavi"));
        var order = await SendAsync(manager, await OrderAsync(manager, steak, "Medium", wine.Name));

        var ticket = Assert.Single(await TicketsAsync(manager, order.Id));

        Assert.Equal([PreparationStation.Kitchen, PreparationStation.Bar], ticket.Items.Select(i => i.StationType));
    }

    [Fact]
    public async Task Tickets_SameDish_ShareALineOnlyWithTheSameOptions()
    {
        var manager = await LoginAsync(Manager);
        var (steak, mash) = await CreateSteakAsync();
        var order = await OrderAsync(manager, steak, "Medium", mash.Name);
        await AddAsync(manager, order.Id, steak, "Medium", mash.Name);
        await AddAsync(manager, order.Id, steak, "Rare", mash.Name);
        await SendAsync(manager, order);

        var grill = Assert.Single(await StationTicketsAsync(manager, steak.StationId, order.Id)).Items;
        var hot = Assert.Single(await StationTicketsAsync(manager, mash.StationId, order.Id)).Items;
        var pass = Assert.Single(await TicketsAsync(manager, order.Id)).Items;

        Assert.Equal([("Medium", 2), ("Rare", 1)], grill.Select(i => (i.Options.Single().Name, i.Quantity)));
        Assert.Equal(3, Assert.Single(hot).Quantity);
        Assert.Equal([(steak.Name, 2), (mash.Name, 2), (steak.Name, 1), (mash.Name, 1)], pass.Select(i => (i.Name, i.Quantity)));
    }

    [Fact]
    public async Task Ready_DishAndSide_TellsTheFloorOnceAndTakesItBackOnce()
    {
        var manager = await LoginAsync(Manager);
        var (steak, mash) = await CreateSteakAsync();
        var order = await SendAsync(manager, await OrderAsync(manager, steak, "Medium", mash.Name));
        await using var floor = await ConnectAsync(manager);
        // Any call: the connection only counts as on the floor once the server has answered one.
        await floor.InvokeAsync("LeavePass");
        var told = new List<string>();
        var allArrived = new TaskCompletionSource();
        floor.On<ItemEvent>("ItemReady", e => told.Add($"{e.ItemName} ready"));
        floor.On<ItemEvent>("ItemReadyUndone", e => told.Add($"{e.ItemName} undone"));
        floor.On("MenuChanged", allArrived.SetResult);

        foreach (var (item, action) in new[] { (0, "ready"), (1, "ready"), (1, "undo-ready"), (0, "undo-ready") })
            await ItemActionAsync(manager, order.Id, order.Items[item].Id, action);
        await manager.PatchAsJsonAsync($"/api/menu/items/{steak.Id}/price", new ChangePriceRequest(13m), Json);
        await allArrived.Task.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal([$"{steak.Name} ready", $"{steak.Name} undone"], told.Order());
    }

    [Fact]
    public async Task FullService_DishWithSide_PaidByItemsAndPrintedOnTheReceipt()
    {
        var manager = await LoginAsync(Manager);
        var (steak, mash) = await CreateSteakAsync();
        var order = await OrderAsync(manager, steak, "Medium", "Pepper Sauce", mash.Name);
        await AddItemAsync(manager, order.Id, (await CreateDishAsync("Lobio")).Id, Course.Course1);
        await SendAsync(manager, order);
        order = await ItemActionAsync(manager, order.Id, order.Items[0].Id, "serve");

        var paid = await PayAsync(manager, order.Id, new TakePaymentRequest(null, [order.Items[0].Id], PaymentMethod.Card, 0m, null));

        var receipt = await manager.GetFromJsonAsync<ReceiptResponse>($"/api/orders/{order.Id}/receipt", Json);
        Assert.Equal([OrderItemStatus.Served, OrderItemStatus.Served, OrderItemStatus.Pending], order.Items.Select(i => i.Status));
        Assert.Equal((17.50m, 12.50m), (paid.PaidAmount, paid.Balance));
        Assert.Equal((steak.Name, 12.50m), (receipt!.Lines[0].Name, receipt.Lines[0].Total));
        Assert.Equal(
            [new ReceiptOption("Medium", 0m, 0m, "A"), new ReceiptOption("Pepper Sauce", 2.50m, 2.50m, "A"), new ReceiptOption(mash.Name, 2.50m, 2.50m, "A")],
            receipt.Lines[0].Options);
        Assert.Equal(receipt.Total, receipt.Lines.Sum(l => l.Total + l.Options.Sum(o => o.Total)));
    }

    [Fact]
    public async Task Pay_OnlyTheSide_Returns400()
    {
        var manager = await LoginAsync(Manager);
        var (steak, mash) = await CreateSteakAsync();
        var order = await OrderAsync(manager, steak, "Medium", mash.Name);

        var response = await manager.PostAsJsonAsync(
            $"/api/orders/{order.Id}/payments", new TakePaymentRequest(null, [order.Items[1].Id], PaymentMethod.Card, 0m, null), Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task DailyReport_DishWithOptionsAndADrinkAsSide_SplitsTheVat()
    {
        var manager = await LoginAsync(Manager);
        var cashier = await LoginAsync(Factory.WithClock(new FakeTimeProvider(new DateTimeOffset(2031, 4, 2, 19, 0, 0, TimeSpan.Zero))), Waiter);
        var (steak, wine) = await CreateSteakAsync(await CreateDrinkAsync("Saperavi"));
        var order = await SendAsync(manager, await OrderAsync(manager, steak, "Medium", "Pepper Sauce", wine.Name));
        await ItemActionAsync(manager, order.Id, order.Items[0].Id, "serve");
        await PayAsync(cashier, order.Id, new TakePaymentRequest(17.50m, null, PaymentMethod.Card, 0m, null));
        await PostAsync<OrderResponse>(manager, $"/api/orders/{order.Id}/close");

        var report = await manager.GetFromJsonAsync<DailyReportResponse>("/api/reports/daily?date=2031-04-02", Json);

        Assert.Equal(17.50m, report!.GrossSales);
        Assert.Equal([("A", 15.00m), ("B", 2.50m)], report.Vat.Select(v => (v.Letter, v.Gross)));
    }

    [Fact]
    public async Task UpdateGroup_OptionRenamed_KeepsItsIdOnEveryDish()
    {
        var manager = await LoginAsync(Manager);
        var group = await CreateGroupAsync("Doneness", 1, 1, new SaveMenuOptionRequest(null, "Medium", 0m), new SaveMenuOptionRequest(null, "Rare", 0m));
        var dish = await UseGroupsAsync(await CreateDishAsync("Rib Eye"), group);
        var medium = group.Options[0].Id;

        var response = await manager.PutAsJsonAsync(
            $"/api/menu/option-groups/{group.Id}",
            new SaveOptionGroupRequest(group.Name, 1, 1, 1, [new SaveMenuOptionRequest(medium, "Medium 57", 0m)]),
            Json);
        response.EnsureSuccessStatusCode();

        var saved = await manager.GetFromJsonAsync<MenuItemResponse>($"/api/menu/items/{dish.Id}", Json);
        var option = Assert.Single(Assert.Single(saved!.OptionGroups).Options);
        Assert.Equal((medium, "Medium 57"), (option.Id, option.Name));
    }

    [Fact]
    public async Task UpdateDish_WithoutOptionGroupIds_KeepsItsGroups()
    {
        var (steak, _) = await CreateSteakAsync();

        var saved = await UseGroupsAsync(steak, null);

        Assert.Equal(3, saved.OptionGroups.Count);
    }

    [Theory]
    [InlineData("delete a group in use")]
    [InlineData("delete a dish that is a side")]
    [InlineData("give a side a required group")]
    public async Task ChangeMenu_StillNeededOrImpossible_Returns409(string change)
    {
        var manager = await LoginAsync(Manager);
        var (steak, mash) = await CreateSteakAsync();
        var doneness = steak.OptionGroups[0];

        var response = change switch
        {
            "delete a group in use" => await manager.DeleteAsync($"/api/menu/option-groups/{doneness.Id}"),
            "delete a dish that is a side" => await manager.DeleteAsync($"/api/menu/items/{mash.Id}"),
            _ => await manager.PutAsJsonAsync($"/api/menu/items/{mash.Id}", ToRequest(mash, [doneness.Id]), Json)
        };

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task CreateGroup_SideThatNeedsAChoiceItself_Returns400()
    {
        var manager = await LoginAsync(Manager);
        var (steak, _) = await CreateSteakAsync();

        var response = await manager.PostAsJsonAsync(
            "/api/menu/option-groups", new SaveOptionGroupRequest("Extra", 0, 1, 1, [new SaveMenuOptionRequest(null, null, 0m, null, steak.Id)]), Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task OptionGroups_AsWaiter_Returns403()
    {
        var waiter = await LoginAsync(Waiter);

        var response = await waiter.GetAsync("/api/menu/option-groups");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // 12.50 with a doneness, a sauce for 2.50, and a side for 2.50 that a station of its own makes.
    private async Task<(MenuItemResponse Steak, MenuItemResponse Side)> CreateSteakAsync(MenuItemResponse? side = null)
    {
        side ??= await CreateDishAsync("Truffle Mash", (await CreateKitchenStationAsync()).Id);
        var doneness = await CreateGroupAsync("Doneness", 1, 1, new SaveMenuOptionRequest(null, "Medium", 0m), new SaveMenuOptionRequest(null, "Rare", 0m));
        var sauce = await CreateGroupAsync("Sauce", 0, 3, new SaveMenuOptionRequest(null, "Pepper Sauce", 2.50m, [Allergen.Milk]));
        var sides = await CreateGroupAsync("Side", 1, 1, new SaveMenuOptionRequest(null, null, 2.50m, null, side.Id));

        return (await UseGroupsAsync(await CreateDishAsync("Rib Eye"), doneness, sauce, sides), side);
    }

    private async Task<OptionGroupResponse> CreateGroupAsync(string name, int min, int max, params SaveMenuOptionRequest[] options) =>
        await PostAsync<OptionGroupResponse>(
            await LoginAsync(Manager),
            "/api/menu/option-groups",
            new SaveOptionGroupRequest($"{name} {Guid.NewGuid().ToString("N")[..6]}", min, max, 1, options));

    private async Task<MenuItemResponse> UseGroupsAsync(MenuItemResponse dish, params OptionGroupResponse[]? groups)
    {
        var manager = await LoginAsync(Manager);
        var response = await manager.PutAsJsonAsync($"/api/menu/items/{dish.Id}", ToRequest(dish, groups?.Select(g => g.Id).ToList()), Json);
        response.EnsureSuccessStatusCode();
        return await ReadAsync<MenuItemResponse>(response);
    }

    private static UpdateMenuItemRequest ToRequest(MenuItemResponse dish, IReadOnlyList<Guid>? groupIds) =>
        new(dish.Name, dish.Description, dish.Price, dish.CategoryId, dish.StationId, dish.PreparationTimeInMinutes, dish.Allergens, groupIds);

    private static List<Guid> Pick(MenuItemResponse dish, params string[] names) =>
        dish.OptionGroups.SelectMany(g => g.Options).Where(o => names.Contains(o.Name)).Select(o => o.Id).ToList();

    private Task<OrderResponse> OrderAsync(HttpClient client, MenuItemResponse dish, params string[] options) =>
        OrderAsync(client, dish, options, notes: null);

    private async Task<OrderResponse> OrderAsync(HttpClient client, MenuItemResponse dish, string[] options, string? notes)
    {
        var order = await OpenOrderAsync(client, (await CreateTableAsync()).Id);
        return await PostAsync<OrderResponse>(
            client, $"/api/orders/{order.Id}/items", new AddOrderItemRequest(dish.Id, 1, Course.Course1, notes, null, Pick(dish, options)));
    }

    private static Task<OrderResponse> AddAsync(HttpClient client, Guid orderId, MenuItemResponse dish, params string[] options) =>
        PostAsync<OrderResponse>(client, $"/api/orders/{orderId}/items", new AddOrderItemRequest(dish.Id, 1, Course.Course1, null, null, Pick(dish, options)));

    private static Task<OrderResponse> SendAsync(HttpClient client, OrderResponse order) =>
        PostAsync<OrderResponse>(client, $"/api/orders/{order.Id}/send");

    private static Task<OrderResponse> ItemActionAsync(HttpClient client, Guid orderId, Guid itemId, string action) =>
        PostAsync<OrderResponse>(client, $"/api/orders/{orderId}/items/{itemId}/{action}");
}
