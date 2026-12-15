using System.Net;

namespace RestaurantOS.IntegrationTests;

[Collection(ApiCollection.Name)]
public class TableTests : ApiTestBase
{
    public TableTests(ApiFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Free_TableWithOpenOrder_Returns409()
    {
        var table = await CreateTableAsync();
        var waiter = await LoginAsync(Waiter);
        await OpenOrderAsync(waiter, table.Id);

        var response = await waiter.PostAsync($"/api/tables/{table.Id}/free", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }
}
