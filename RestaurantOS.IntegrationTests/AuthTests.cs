using System.Net;
using System.Net.Http.Json;
using RestaurantOS.Application.Authentication;
using RestaurantOS.Application.Orders;

namespace RestaurantOS.IntegrationTests;

[Collection(ApiCollection.Name)]
public class AuthTests : ApiTestBase
{
    public AuthTests(ApiFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Login_WrongPassword_Returns401()
    {
        var client = Factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(Waiter, "wrong-password"), Json);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_CorrectPassword_ReturnsToken()
    {
        var client = Factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(Waiter, ApiFactory.StaffPassword), Json);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace((await ReadAsync<AuthResponse>(response)).Token));
    }

    [Fact]
    public async Task GetTables_WithoutToken_Returns401()
    {
        var client = Factory.CreateClient();

        var response = await client.GetAsync("/api/tables");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task VoidOrder_AsWaiter_Returns403()
    {
        var waiter = await LoginAsync(Waiter);

        var response = await waiter.PostAsJsonAsync($"/api/orders/{Guid.NewGuid()}/void", new VoidOrderRequest("Guests left"), Json);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
