using Microsoft.AspNetCore.SignalR;
using RestaurantOS.Application.Common.Interfaces;

namespace RestaurantOS.API.Realtime;

public class SignalRKitchenNotifier : IKitchenNotifier
{
    private readonly IHubContext<KitchenHub> _hub;

    public SignalRKitchenNotifier(IHubContext<KitchenHub> hub)
    {
        _hub = hub;
    }

    public Task OrderChangedAsync(Guid orderId, IEnumerable<Guid> stationIds, CancellationToken cancellationToken = default)
    {
        var groups = stationIds
            .Distinct()
            .Select(KitchenHub.StationGroup)
            .Append(KitchenHub.PassGroup)
            .Append(KitchenHub.FloorGroup)
            .ToList();

        return _hub.Clients.Groups(groups).SendAsync("OrderChanged", new { orderId }, cancellationToken);
    }

    public Task ItemReadyAsync(Guid orderId, int? tableNumber, string itemName, CancellationToken cancellationToken = default) =>
        _hub.Clients.Group(KitchenHub.FloorGroup)
            .SendAsync("ItemReady", new { orderId, tableNumber, itemName }, cancellationToken);

    public Task ItemReadyUndoneAsync(Guid orderId, int? tableNumber, string itemName, CancellationToken cancellationToken = default) =>
        _hub.Clients.Group(KitchenHub.FloorGroup)
            .SendAsync("ItemReadyUndone", new { orderId, tableNumber, itemName }, cancellationToken);

    // Waiters, hosts and managers (the floor group) see tables and reservations.
    public Task FloorChangedAsync(CancellationToken cancellationToken = default) =>
        _hub.Clients.Group(KitchenHub.FloorGroup).SendAsync("FloorChanged", cancellationToken);

    // Everyone shows the menu: waiters order from it, kitchen and bar 86 items on it.
    public Task MenuChangedAsync(CancellationToken cancellationToken = default) =>
        _hub.Clients.All.SendAsync("MenuChanged", cancellationToken);
}