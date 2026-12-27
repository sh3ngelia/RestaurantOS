using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Application.Kitchen;

// One line on a ticket. Identical order items share a line, so an action on it needs all their ids.
// IsNew marks an item of a later round that nobody has started yet.
// Sides says what goes with a dish and who makes it. A side has a line of its own too, with SideOf set.
public record KitchenTicketItemResponse(
    IReadOnlyList<Guid> ItemIds,
    string Name,
    int Quantity,
    Course Course,
    int? SeatNumber,
    string? Notes,
    IReadOnlyList<Allergen> Allergens,
    OrderItemStatus Status,
    Guid StationId,
    string StationName,
    PreparationStation StationType,
    int RoundNumber,
    DateTime SentAt,
    bool IsNew,
    DateTime? FiredAt,
    IReadOnlyList<KitchenOptionResponse> Options,
    IReadOnlyList<KitchenSideResponse> Sides,
    KitchenSideOfResponse? SideOf);

// IsVariant: the answer to a "choose 1" group such as the doneness, which the kitchen counts apart.
public record KitchenOptionResponse(string Name, IReadOnlyList<Allergen> Allergens, bool IsVariant);

public record KitchenSideResponse(string Name, string StationName);

// IsBelowDish: the line follows the one of its dish, as on the pass. At a station the side stands alone.
public record KitchenSideOfResponse(string DishName, bool IsBelowDish);

// One order on one screen, with every round in it. FiredAt is when the oldest item still open was fired.
// The courses are the whole order's: the next one may be held at another station only.
public record KitchenTicketResponse(
    Guid OrderId,
    string OrderNumber,
    int? TableNumber,
    string? WaiterName,
    Course? CurrentCourse,
    Course? NextCourse,
    DateTime? FiredAt,
    IReadOnlyList<KitchenTicketItemResponse> Items);

// Today's average time from "fired" to "ready", per item.
public record KitchenStatsResponse(
    int CompletedItems,
    int? AverageTicketSeconds);