using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using RestaurantOS.Application.Authentication;
using RestaurantOS.Application.Kitchen;
using RestaurantOS.Application.Menu;
using RestaurantOS.Application.Orders;
using RestaurantOS.Application.Stations;
using RestaurantOS.Application.Tables;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.IntegrationTests;

public abstract class ApiTestBase
{
    protected const string Manager = ApiFactory.ManagerEmail;
    protected const string Host = "sara@restaurantos.local";
    protected const string Waiter = "lukas@restaurantos.local";
    protected const string Kitchen = "mia@restaurantos.local";
    protected const string Bar = "tom@restaurantos.local";
    protected const string Accountant = "clara@restaurantos.local";

    protected static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    protected ApiTestBase(ApiFactory factory)
    {
        Factory = factory;
    }

    protected ApiFactory Factory { get; }

    protected Task<HttpClient> LoginAsync(string email, string? password = null) => LoginAsync(Factory, email, password);

    protected static async Task<HttpClient> LoginAsync(WebApplicationFactory<Program> factory, string email, string? password = null)
    {
        var client = factory.CreateClient();
        password ??= email == Manager ? ApiFactory.ManagerPassword : ApiFactory.StaffPassword;

        var auth = await PostAsync<AuthResponse>(client, "/api/auth/login", new LoginRequest(email, password));

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return client;
    }

    protected async Task<TableResponse> CreateTableAsync()
    {
        var manager = await LoginAsync(Manager);
        return await PostAsync<TableResponse>(manager, "/api/tables", new CreateTableRequest(Factory.NextTableNumber(), 4));
    }

    protected async Task<MenuItemResponse> CreateDishAsync(string name, Guid? stationId = null)
    {
        var manager = await LoginAsync(Manager);
        var stations = await manager.GetFromJsonAsync<List<StationResponse>>("/api/stations", Json);
        var categories = await manager.GetFromJsonAsync<List<MenuCategoryResponse>>("/api/menu/categories", Json);

        var request = new CreateMenuItemRequest(
            $"{name} {Guid.NewGuid().ToString("N")[..6]}",
            null,
            12.50m,
            categories![0].Id,
            stationId ?? stations!.First(s => s.Type == PreparationStation.Kitchen).Id,
            10,
            null);

        return await PostAsync<MenuItemResponse>(manager, "/api/menu/items", request);
    }

    protected async Task<MenuItemResponse> CreateDrinkAsync(string name)
    {
        var manager = await LoginAsync(Manager);
        var stations = await manager.GetFromJsonAsync<List<StationResponse>>("/api/stations", Json);
        var categories = await manager.GetFromJsonAsync<List<MenuCategoryResponse>>("/api/menu/categories", Json);

        var request = new CreateMenuItemRequest(
            $"{name} {Guid.NewGuid().ToString("N")[..6]}",
            null,
            4.00m,
            categories!.First(c => c.VatRate == VatRate.Standard).Id,
            stations!.First(s => s.Type == PreparationStation.Bar).Id,
            2,
            null);

        return await PostAsync<MenuItemResponse>(manager, "/api/menu/items", request);
    }

    // Opens an order on a new table and takes every item through to served.
    protected async Task<OrderResponse> ServedOrderAsync(HttpClient waiter, params MenuItemResponse[] menuItems)
    {
        var manager = await LoginAsync(Manager);
        var table = await CreateTableAsync();
        var order = await OpenOrderAsync(waiter, table.Id);

        foreach (var menuItem in menuItems)
            order = await AddItemAsync(waiter, order.Id, menuItem.Id);

        await PostAsync<OrderResponse>(waiter, $"/api/orders/{order.Id}/send");

        foreach (var item in order.Items)
        {
            await PostAsync<OrderResponse>(manager, $"/api/orders/{order.Id}/items/{item.Id}/ready");
            order = await PostAsync<OrderResponse>(waiter, $"/api/orders/{order.Id}/items/{item.Id}/serve");
        }

        return order;
    }

    protected static Task<OrderResponse> PayAsync(HttpClient client, Guid orderId, TakePaymentRequest request) =>
        PostAsync<OrderResponse>(client, $"/api/orders/{orderId}/payments", request);

    protected static Task<OrderResponse> OpenOrderAsync(HttpClient waiter, Guid tableId) =>
        PostAsync<OrderResponse>(waiter, "/api/orders", new OpenOrderRequest(tableId, null));

    protected static Task<OrderResponse> AddItemAsync(HttpClient waiter, Guid orderId, Guid menuItemId, Course course = Course.Course2) =>
        PostAsync<OrderResponse>(waiter, $"/api/orders/{orderId}/items", new AddOrderItemRequest(menuItemId, 1, course, null, null));

    protected static async Task<T> PostAsync<T>(HttpClient client, string url, object? body = null)
    {
        var response = body is null
            ? await client.PostAsync(url, null)
            : await client.PostAsJsonAsync(url, body, Json);

        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"POST {url} returned {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");

        return await ReadAsync<T>(response);
    }

    protected static async Task<T> ReadAsync<T>(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<T>(Json))!;

    protected sealed record ItemEvent(Guid OrderId, int? TableNumber, string ItemName);

    // The test server has no real socket, so the hub is reached through its handler.
    protected async Task<HubConnection> ConnectAsync(HttpClient signedIn)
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

    protected async Task<StationResponse> CreateKitchenStationAsync() =>
        await PostAsync<StationResponse>(
            await LoginAsync(Manager),
            "/api/stations",
            new CreateStationRequest($"Grill {Guid.NewGuid().ToString("N")[..6]}", PreparationStation.Kitchen, false, 50));

    protected static Task<List<KitchenTicketResponse>> TicketsAsync(HttpClient kitchen, Guid orderId) =>
        TicketsAsync(kitchen, "type=Kitchen", orderId);

    protected static Task<List<KitchenTicketResponse>> StationTicketsAsync(HttpClient client, Guid stationId, Guid orderId) =>
        TicketsAsync(client, $"stationId={stationId}", orderId);

    protected static async Task<List<KitchenTicketResponse>> TicketsAsync(HttpClient client, string screen, Guid orderId)
    {
        var tickets = await client.GetFromJsonAsync<List<KitchenTicketResponse>>($"/api/kitchen/tickets?{screen}", Json);
        return tickets!.Where(t => t.OrderId == orderId).ToList();
    }
}
