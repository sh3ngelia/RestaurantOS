using RestaurantOS.Application.Common;
using RestaurantOS.Application.Common.Exceptions;
using RestaurantOS.Application.Common.Interfaces;
using RestaurantOS.Domain.Entities;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Application.Receipts;

public class ReceiptService : IReceiptService
{
    private const string Notice = "Demo receipt. Not a fiscal receipt: no TSE signature under KassenSichV.";

    private readonly IOrderRepository _orderRepository;
    private readonly ITableRepository _tableRepository;
    private readonly IUserRepository _userRepository;
    private readonly RestaurantInfo _restaurant;
    private readonly TimeProvider _timeProvider;

    public ReceiptService(
        IOrderRepository orderRepository,
        ITableRepository tableRepository,
        IUserRepository userRepository,
        RestaurantInfo restaurant,
        TimeProvider timeProvider)
    {
        _orderRepository = orderRepository;
        _tableRepository = tableRepository;
        _userRepository = userRepository;
        _restaurant = restaurant;
        _timeProvider = timeProvider;
    }

    public async Task<ReceiptResponse> GetAsync(Guid orderId, CancellationToken cancellationToken = default)
    {
        var order = await _orderRepository.GetByIdAsync(orderId, cancellationToken)
            ?? throw new NotFoundException("Order", orderId);

        // An order that has ended prints what was saved at that moment; an open one shows the current table and names.
        var tableNumber = order.ClosedTableNumber
            ?? (order.TableId is { } tableId ? (await _tableRepository.GetByIdAsync(tableId, cancellationToken))?.TableNumber : null);
        var staff = (await _userRepository.GetAllAsync(cancellationToken)).ToDictionary(u => u.Id, u => u.FullName);

        var issuedAtUtc = order.Payments.Count > 0
            ? order.Payments.Max(p => p.PaidAt)
            : _timeProvider.GetUtcNow().UtcDateTime;

        var lines = order.Dishes()
            .Where(d => d.Status != OrderItemStatus.Cancelled)
            .Select(d => (Dish: d, Options: OptionsOf(order, d)))
            .GroupBy(l => (l.Dish.MenuItemName, l.Dish.UnitPrice, l.Dish.VatRate, Options: string.Join('\n', l.Options)))
            .Select(g => ToLine(g.Key.MenuItemName, g.Key.UnitPrice, g.Key.VatRate, g.Sum(l => l.Dish.Quantity), g.First().Options))
            .ToList();

        var vat = order.VatBreakdown()
            .Select(l => new ReceiptVatLine(l.Rate.Letter(), l.Percent, l.Net, l.VatAmount, l.Gross))
            .ToList();

        var payments = order.Payments
            .OrderBy(p => p.PaidAt)
            .Select(p => new ReceiptPayment(
                p.Method,
                p.Amount,
                p.Tip,
                p.AmountTendered,
                p.Change,
                p.ReceivedByName ?? staff.GetValueOrDefault(p.ReceivedByUserId)))
            .ToList();

        return new ReceiptResponse(
            _restaurant.Name,
            _restaurant.Address,
            order.OrderNumber,
            tableNumber,
            order.ClosedWaiterName ?? (order.WaiterId is { } waiterId ? staff.GetValueOrDefault(waiterId) : null),
            RestaurantClock.ToLocal(issuedAtUtc),
            lines,
            order.TotalAmount,
            vat,
            payments,
            order.PaidAmount,
            order.Balance,
            order.TipAmount,
            Notice);
    }

    private sealed record PrintedOption(string Name, decimal Surcharge, VatRate VatRate);

    private static List<PrintedOption> OptionsOf(Order order, OrderItem dish) =>
        dish.Options.Select(o => new PrintedOption(o.Name, o.Surcharge, dish.VatRate))
            .Concat(order.SidesOf(dish).Select(s => new PrintedOption(s.MenuItemName, s.UnitPrice, s.VatRate)))
            .ToList();

    private static ReceiptLine ToLine(string name, decimal unitPrice, VatRate vatRate, int quantity, List<PrintedOption> options) =>
        new(
            quantity,
            name,
            unitPrice,
            unitPrice * quantity,
            vatRate.Letter(),
            options.Select(o => new ReceiptOption(o.Name, o.Surcharge, o.Surcharge * quantity, o.VatRate.Letter())).ToList());
}
