using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Application.Kitchen;

public record KitchenTicketItemResponse(
    Guid Id,
    string Name,
    int Quantity,
    Course Course,
    int? SeatNumber,
    string? Notes,
    IReadOnlyList<Allergen> Allergens,
    OrderItemStatus Status,
    Guid StationId,
    string StationName,
    DateTime? FiredAt);

// One round of an order. IsNew marks an add-on (round 2 and later) that nobody has started yet.
public record KitchenTicketResponse(
    Guid OrderId,
    string OrderNumber,
    int? TableNumber,
    int RoundNumber,
    DateTime SentAt,
    bool IsNew,
    DateTime FiredAt,
    IReadOnlyList<KitchenTicketItemResponse> Items);

// Today's average time from "fired" to "ready", per item.
public record KitchenStatsResponse(
    int CompletedItems,
    int? AverageTicketSeconds);