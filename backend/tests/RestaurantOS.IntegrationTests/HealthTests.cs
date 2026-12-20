using System.Net;

namespace RestaurantOS.IntegrationTests;

[Collection(ApiCollection.Name)]
public class HealthTests : ApiTestBase
{
    public HealthTests(ApiFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Health_WithoutToken_Returns200()
    {
        var client = Factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
