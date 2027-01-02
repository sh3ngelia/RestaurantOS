using System.Net;
using System.Net.Http.Json;
using RestaurantOS.Application.Menu;
using RestaurantOS.Application.Orders;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.IntegrationTests;

[Collection(ApiCollection.Name)]
public class CourseTests : ApiTestBase
{
    public CourseTests(ApiFactory factory) : base(factory)
    {
    }

    [Theory]
    [InlineData(9, HttpStatusCode.OK)]
    [InlineData(20, HttpStatusCode.OK)]
    [InlineData(21, HttpStatusCode.BadRequest)]
    public async Task AddItem_HighCourse_IsAcceptedUpToTwenty(int course, HttpStatusCode expected)
    {
        var waiter = await LoginAsync(Waiter);
        var dish = await CreateDishAsync("Pkhali");
        var order = await OpenOrderAsync(waiter, (await CreateTableAsync()).Id);

        var response = await waiter.PostAsJsonAsync($"/api/orders/{order.Id}/items", new { menuItemId = dish.Id, quantity = 1, course });

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task AddItem_WithoutACourseWhileALaterOneRuns_JoinsItAndIsFiredWhenSent()
    {
        var waiter = await LoginAsync(Waiter);
        var starter = await CreateDishAsync("Pkhali");
        var order = await SendAsync(waiter, (starter, 1), (await CreateDishAsync("Mtsvadi"), 2));
        await PostAsync<OrderResponse>(waiter, $"/api/orders/{order.Id}/fire-next");

        await PostAsync<OrderResponse>(waiter, $"/api/orders/{order.Id}/items", new AddOrderItemRequest(starter.Id, 1, null, null, null));
        order = await PostAsync<OrderResponse>(waiter, $"/api/orders/{order.Id}/send");

        Assert.Equal((2, OrderItemStatus.Pending), (order.Items[2].Course, order.Items[2].Status));
    }

    [Fact]
    public async Task MoveItems_ToANewCourse_IsOnHoldAfterReloading()
    {
        var waiter = await LoginAsync(Waiter);
        var order = await SendAsync(waiter, (await CreateDishAsync("Pkhali"), 1));
        order = await AddItemAsync(waiter, order.Id, (await CreateDishAsync("Mchadi")).Id, 1);

        await PostAsync<OrderResponse>(waiter, $"/api/orders/{order.Id}/items/move", new MoveOrderItemsRequest([order.Items[1].Id], 2));
        await PostAsync<OrderResponse>(waiter, $"/api/orders/{order.Id}/send");

        var saved = (await waiter.GetFromJsonAsync<OrderResponse>($"/api/orders/{order.Id}", Json))!;
        Assert.Equal((2, OrderItemStatus.Held), (saved.Items[1].Course, saved.Items[1].Status));
    }

    [Fact]
    public async Task Tickets_AddOnInAnEarlierCourse_IsListedInItsCourseMarkedNew()
    {
        var waiter = await LoginAsync(Waiter);
        var order = await SendAsync(waiter, (await CreateDishAsync("Pkhali"), 1), (await CreateDishAsync("Mtsvadi"), 2));
        await AddItemAsync(waiter, order.Id, (await CreateDishAsync("Mchadi")).Id, 1);
        await PostAsync<OrderResponse>(waiter, $"/api/orders/{order.Id}/send");

        var ticket = Assert.Single(await TicketsAsync(await LoginAsync(Kitchen), order.Id));

        Assert.Equal([(1, false), (1, true), (2, false)], ticket.Items.Select(i => (i.Course, i.IsNew)));
    }

    private async Task<OrderResponse> SendAsync(HttpClient waiter, params (MenuItemResponse Dish, int Course)[] items)
    {
        var order = await OpenOrderAsync(waiter, (await CreateTableAsync()).Id);

        foreach (var (dish, course) in items)
            await AddItemAsync(waiter, order.Id, dish.Id, course);

        return await PostAsync<OrderResponse>(waiter, $"/api/orders/{order.Id}/send");
    }
}
