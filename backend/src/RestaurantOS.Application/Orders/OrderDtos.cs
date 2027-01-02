using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Application.Orders;

public record OrderItemResponse(
    Guid Id,
    Guid MenuItemId,
    string Name,
    decimal UnitPrice,
    int Quantity,
    decimal TotalPrice,
    int Course,
    Guid StationId,
    string StationName,
    PreparationStation StationType,
    IReadOnlyList<Allergen> Allergens,
    int? SeatNumber,
    string? Notes,
    OrderItemStatus Status,
    DateTime? FiredAt,
    DateTime? ReadyAt,
    VatRate VatRate,
    decimal VatPercent,
    Guid? PaymentId,
    IReadOnlyList<OrderItemOptionResponse> Options,
    Guid? ParentItemId,
    Guid? SideOptionId,
    bool FiresImmediately);

// An instruction such as "Medium". A prepared side is an item of its own, right after the dish in ParentItemId.
public record OrderItemOptionResponse(Guid OptionId, string Name, decimal Surcharge, IReadOnlyList<Allergen> Allergens);

public record OrderResponse(
    Guid Id,
    string OrderNumber,
    OrderType Type,
    OrderStatus Status,
    Guid? TableId,
    int? TableNumber,
    Guid? WaiterId,
    string? Notes,
    int? CurrentCourse,
    decimal TotalAmount,
    DateTime CreatedAt,
    IReadOnlyList<OrderItemResponse> Items,
    string? VoidReason,
    decimal PaidAmount,
    decimal Balance,
    decimal TipAmount,
    IReadOnlyList<PaymentResponse> Payments);

public record PaymentResponse(
    Guid Id,
    decimal Amount,
    decimal Tip,
    PaymentMethod Method,
    Guid ReceivedByUserId,
    DateTime PaidAt,
    decimal? AmountTendered,
    decimal? Change,
    IReadOnlyList<Guid> ItemIds);

public record OpenOrderRequest(Guid TableId, string? Notes);

// Without a course the dish goes where Order.AddItem puts it.
public record AddOrderItemRequest(
    Guid MenuItemId,
    int Quantity,
    int? Course,
    string? Notes,
    int? SeatNumber,
    IReadOnlyList<Guid>? OptionIds = null);

public record UpdateOrderItemQuantityRequest(int Quantity);

// Replaces everything that can still change on an unsent item; Notes and SeatNumber are cleared when null.
// Without OptionIds the options stay as they are.
public record UpdateOrderItemRequest(
    int Quantity,
    int Course,
    string? Notes,
    int? SeatNumber,
    IReadOnlyList<Guid>? OptionIds = null);

public record MoveOrderItemsRequest(IReadOnlyList<Guid> ItemIds, int Course);

public record MarkItemsReadyRequest(IReadOnlyList<Guid> ItemIds);

public record VoidOrderRequest(string Reason);

// Either an amount, or the items the guest pays for.
public record TakePaymentRequest(
    decimal? Amount,
    IReadOnlyList<Guid>? ItemIds,
    PaymentMethod Method,
    decimal Tip,
    decimal? AmountTendered);