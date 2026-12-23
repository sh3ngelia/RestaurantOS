using System.Net.Http.Json;
using RestaurantOS.Application.Kitchen;
using RestaurantOS.Application.Orders;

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
