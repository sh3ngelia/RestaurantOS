using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Time.Testing;
using RestaurantOS.Application.Reservations;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.IntegrationTests;

[Collection(ApiCollection.Name)]
public class ReservationTests : ApiTestBase
{
    // Later than the real clock, so tokens issued under the fake clock are still valid for the JWT handler.
    private static readonly DateTimeOffset Start = new(2030, 6, 1, 17, 0, 0, TimeSpan.Zero);

    public ReservationTests(ApiFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Create_InvalidRequest_Returns400WithValidationErrors()
    {
        var host = await LoginAsync(Host);
        var request = new CreateReservationRequest(Guid.NewGuid(), "Nino", "0176 1234567", 0, DateTimeOffset.UtcNow.AddDays(1), null);

        var response = await host.PostAsJsonAsync("/api/reservations", request, Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("GuestCount", (await ReadAsync<ValidationProblemDetails>(response)).Errors.Keys);
    }

    [Fact]
    public async Task Create_TimeBeforeNow_Returns400()
    {
        var table = await CreateTableAsync();
        await using var app = Factory.WithClock(new FakeTimeProvider(Start));
        var host = await LoginAsync(app, Host);

        var response = await host.PostAsJsonAsync("/api/reservations", Booking(table.Id, Start.AddMinutes(-1)), Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_WithinBookingWindowOfAnother_Returns409()
    {
        var table = await CreateTableAsync();
        await using var app = Factory.WithClock(new FakeTimeProvider(Start));
        var host = await LoginAsync(app, Host);
        await PostAsync<ReservationResponse>(host, "/api/reservations", Booking(table.Id, Start.AddHours(3)));

        var response = await host.PostAsJsonAsync("/api/reservations", Booking(table.Id, Start.AddHours(4)), Json);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task MarkNoShow_AfterReservationTime_IsNoShow()
    {
        var table = await CreateTableAsync();
        var clock = new FakeTimeProvider(Start);
        await using var app = Factory.WithClock(clock);
        var host = await LoginAsync(app, Host);
        var reservation = await PostAsync<ReservationResponse>(host, "/api/reservations", Booking(table.Id, Start.AddMinutes(30)));
        clock.Advance(TimeSpan.FromMinutes(45));

        var noShow = await PostAsync<ReservationResponse>(host, $"/api/reservations/{reservation.Id}/no-show");

        Assert.Equal(ReservationStatus.NoShow, noShow.Status);
    }

    private static CreateReservationRequest Booking(Guid tableId, DateTimeOffset time) =>
        new(tableId, "Nino", "0176 1234567", 2, time, null);
}
