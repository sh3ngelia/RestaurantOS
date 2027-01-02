using RestaurantOS.Application.Menu;
using RestaurantOS.Domain.Entities;

namespace RestaurantOS.Application.Orders;

public static class OrderMappings
{
    public static OrderItemResponse ToResponse(this OrderItem item) =>
        new(
            item.Id,
            item.MenuItemId,
            item.MenuItemName,
            item.UnitPrice,
            item.Quantity,
            item.TotalPrice,
            item.Course,
            item.StationId,
            item.StationName,
            item.StationType,
            item.Allergens.ToList(),
            item.SeatNumber,
            item.Notes,
            item.Status,
            item.FiredAt,
            item.ReadyAt,
            item.VatRate,
            item.VatPercent,
            item.PaymentId,
            item.Options.Select(o => new OrderItemOptionResponse(o.OptionId, o.Name, o.Surcharge, o.Allergens.ToList())).ToList(),
            item.ParentItemId,
            item.SideOptionId,
            item.FiresImmediately);

    public static OrderResponse ToResponse(this Order order, int? tableNumber) =>
        new(
            order.Id,
            order.OrderNumber,
            order.Type,
            order.Status,
            order.TableId,
            tableNumber,
            order.WaiterId,
            order.Notes,
            order.CurrentCourse,
            order.TotalAmount,
            order.CreatedAt,
            order.Dishes().SelectMany(d => order.SidesOf(d).Prepend(d)).Select(i => i.ToResponse()).ToList(),
            order.VoidReason,
            order.PaidAmount,
            order.Balance,
            order.TipAmount,
            order.Payments.OrderBy(p => p.PaidAt).Select(p => p.ToResponse(order)).ToList());

    public static PaymentResponse ToResponse(this Payment payment, Order order) =>
        new(
            payment.Id,
            payment.Amount,
            payment.Tip,
            payment.Method,
            payment.ReceivedByUserId,
            payment.PaidAt,
            payment.AmountTendered,
            payment.Change,
            order.Items.Where(i => i.PaymentId == payment.Id).Select(i => i.Id).ToList());
}