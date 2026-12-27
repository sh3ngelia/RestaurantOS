using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Application.Kitchen;

// One line on a ticket. Identical order items share a line, so an action on it needs all their ids.
// IsNew marks an item of a later round that nobody has started yet.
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
    int RoundNumber,
    DateTime SentAt,
    bool IsNew,
    DateTime? FiredAt);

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