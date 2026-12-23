using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using RestaurantOS.Application.Tables;
using RestaurantOS.Infrastructure.Persistence;

namespace RestaurantOS.IntegrationTests;

[Collection(ApiCollection.Name)]
public class TimestampTests : ApiTestBase
{
    public TimestampTests(ApiFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Table_CreatedChangedAndDeleted_TimesComeFromTimeProvider()
    {
        var created = new DateTimeOffset(2031, 4, 1, 12, 0, 0, TimeSpan.Zero);
        var clock = new FakeTimeProvider(created);
        var manager = await LoginAsync(Factory.WithClock(clock), Manager);

        var table = await PostAsync<TableResponse>(manager, "/api/tables", new CreateTableRequest(Factory.NextTableNumber(), 4));
        var afterCreate = await TimesAsync(table.Id);
        clock.Advance(TimeSpan.FromMinutes(5));
        (await manager.PutAsJsonAsync($"/api/tables/{table.Id}", new UpdateTableRequest(table.TableNumber, 6), Json)).EnsureSuccessStatusCode();
        var afterChange = await TimesAsync(table.Id);
        clock.Advance(TimeSpan.FromMinutes(5));
        (await manager.DeleteAsync($"/api/tables/{table.Id}")).EnsureSuccessStatusCode();
        var afterDelete = await TimesAsync(table.Id);

        var start = created.UtcDateTime;
        Assert.Equal((start, null, null), afterCreate);
        Assert.Equal((start, start.AddMinutes(5), null), afterChange);
        Assert.Equal((start, start.AddMinutes(10), start.AddMinutes(10)), afterDelete);
    }

    private async Task<(DateTime CreatedAt, DateTime? UpdatedAt, DateTime? DeletedAt)> TimesAsync(Guid tableId)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<RestaurantDbContext>();
        var table = await db.Tables.IgnoreQueryFilters().AsNoTracking().SingleAsync(t => t.Id == tableId);
        return (table.CreatedAt, table.UpdatedAt, table.DeletedAt);
    }
}
