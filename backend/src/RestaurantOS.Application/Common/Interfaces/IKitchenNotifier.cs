namespace RestaurantOS.Application.Common.Interfaces;

// Pushes "something changed" signals to connected screens; they refetch the data over REST.
public interface IKitchenNotifier
{
    Task OrderChangedAsync(Guid orderId, IEnumerable<Guid> stationIds, CancellationToken cancellationToken = default);

    Task ItemReadyAsync(Guid orderId, int? tableNumber, string itemName, CancellationToken cancellationToken = default);

    Task ItemReadyUndoneAsync(Guid orderId, int? tableNumber, string itemName, CancellationToken cancellationToken = default);

    // A table was seated, held, cleared or edited, or a reservation changed.
    Task FloorChangedAsync(CancellationToken cancellationToken = default);

    // A menu item or category changed, e.g. an item was 86'd or is back on.
    Task MenuChangedAsync(CancellationToken cancellationToken = default);
}