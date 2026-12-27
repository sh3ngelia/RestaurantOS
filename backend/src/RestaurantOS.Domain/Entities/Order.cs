using System.Globalization;
using RestaurantOS.Domain.Billing;
using RestaurantOS.Domain.Common;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Domain.Entities;

public class Order : BaseEntity
{
    public string OrderNumber { get; private set; } = string.Empty;
    public OrderType Type { get; private set; }
    public OrderStatus Status { get; private set; }
    public Guid? TableId { get; private set; }
    public Guid? WaiterId { get; private set; }
    public Guid? CustomerId { get; private set; }
    public string? DeliveryAddress { get; private set; }
    public string? Notes { get; private set; }
    public string? VoidReason { get; private set; }

    // Kept as they were when the order was closed, cancelled or voided, so renaming staff or renumbering
    // a table later can't change a reprinted receipt or the checks list.
    public int? ClosedTableNumber { get; private set; }
    public string? ClosedWaiterName { get; private set; }

    public Course? CurrentCourse { get; private set; }

    public Course? NextCourse => _items
        .Where(i => i.Status == OrderItemStatus.Held)
        .Min(i => (Course?)i.Course);

    private readonly List<OrderItem> _items = new();
    public IReadOnlyCollection<OrderItem> Items => _items.AsReadOnly();

    private readonly List<Payment> _payments = new();
    public IReadOnlyCollection<Payment> Payments => _payments.AsReadOnly();

    private Order() { }

    public Order(
        string orderNumber,
        OrderType type,
        Guid? tableId = null,
        Guid? waiterId = null,
        Guid? customerId = null,
        string? deliveryAddress = null,
        string? notes = null)
    {
        ValidateOrderNumber(orderNumber);
        ValidateOrderType(type, tableId, waiterId, customerId, deliveryAddress);

        OrderNumber = orderNumber;
        Type = type;
        Status = OrderStatus.Opened;
        TableId = tableId;
        WaiterId = waiterId;
        CustomerId = customerId;
        DeliveryAddress = deliveryAddress;
        Notes = notes;
    }

    public decimal TotalAmount => _items
        .Where(i => i.Status != OrderItemStatus.Cancelled)
        .Sum(i => i.TotalPrice);

    public decimal PaidAmount => _payments.Sum(p => p.Amount);

    public decimal Balance => TotalAmount - PaidAmount;

    public decimal TipAmount => _payments.Sum(p => p.Tip);

    public IReadOnlyList<VatLine> VatBreakdown() =>
        Vat.Breakdown(_items
            .Where(i => i.Status != OrderItemStatus.Cancelled)
            .Select(i => (i.VatRate, i.VatPercent, i.TotalPrice)));

    public OrderItem AddItem(MenuItem menuItem, int quantity, Course course, string? notes = null, int? seatNumber = null)
    {
        EnsureOpen();

        if (!menuItem.IsAvailable)
            throw new DomainException($"{menuItem.Name} is not available right now.");

        ValidateCourse(course);

        var item = new OrderItem(Id, menuItem, quantity, course, notes, seatNumber);
        _items.Add(item);
        MarkAsUpdated();
        return item;
    }

    public void RemoveItem(Guid itemId)
    {
        EnsureOpen();
        var item = GetItem(itemId);

        if (item.Status != OrderItemStatus.Draft)
            throw new DomainException("Only items that have not been sent can be removed. Cancel the item instead.");

        EnsureBillStaysCovered(item, 0, "removed");
        _items.Remove(item);
        MarkAsUpdated();
    }

    public void UpdateItemQuantity(Guid itemId, int quantity) =>
        ChangeItem(itemId, i =>
        {
            EnsureBillStaysCovered(i, i.UnitPrice * quantity, "changed");
            i.UpdateQuantity(quantity);
        });

    public void UpdateItem(Guid itemId, int quantity, Course course, string? notes, int? seatNumber) =>
        ChangeItem(itemId, i =>
        {
            ValidateCourse(course);
            EnsureBillStaysCovered(i, i.UnitPrice * quantity, "changed");
            i.Update(quantity, course, notes, seatNumber);
        });

    public void SendRound(IReadOnlyCollection<Guid> unavailableMenuItemIds, DateTime utcNow)
    {
        EnsureOpen();

        var drafts = _items.Where(i => i.Status == OrderItemStatus.Draft).ToList();
        if (drafts.Count == 0)
            throw new DomainException("There are no new items to send.");

        // An item can be 86'd after the waiter added it but before the round is sent.
        var soldOut = drafts
            .Where(i => unavailableMenuItemIds.Contains(i.MenuItemId))
            .Select(i => i.MenuItemName)
            .Distinct()
            .ToList();

        if (soldOut.Count > 0)
            throw new DomainException(
                $"Sold out: {string.Join(", ", soldOut)}. Remove {(soldOut.Count == 1 ? "it" : "them")} from the order before sending.");

        var kitchenDrafts = drafts.Where(i => !i.FiresImmediately).ToList();
        if (CurrentCourse is null && kitchenDrafts.Count > 0)
            CurrentCourse = kitchenDrafts.Min(i => i.Course);

        var roundNumber = (_items.Max(i => i.RoundNumber) ?? 0) + 1;

        foreach (var item in drafts)
        {
            var fireNow = item.FiresImmediately || item.Course <= CurrentCourse;
            item.Send(roundNumber, fireNow, utcNow);
        }

        MarkAsUpdated();
    }

    public void FireNextCourse(DateTime utcNow)
    {
        EnsureOpen();

        if (NextCourse is not { } nextCourse)
            throw new DomainException("There is no held course to fire.");

        CurrentCourse = nextCourse;

        foreach (var item in _items.Where(i => i.Status == OrderItemStatus.Held && i.Course == nextCourse))
            item.Fire(utcNow);

        MarkAsUpdated();
    }

    public void StartItem(Guid itemId) => ChangeItem(itemId, i => i.StartPreparation());
    public void MarkItemReady(Guid itemId, DateTime utcNow) => ChangeItem(itemId, i => i.MarkAsReady(utcNow));

    // Bumping a ticket. Anything that can't be ready yet, such as an item on hold, is left as it is.
    public IReadOnlyList<OrderItem> MarkItemsReady(IReadOnlyCollection<Guid> itemIds, DateTime utcNow)
    {
        EnsureOpen();
        var items = _items.Where(i => itemIds.Contains(i.Id) && i.IsInPreparation).ToList();

        foreach (var item in items)
            item.MarkAsReady(utcNow);

        if (items.Count > 0)
            MarkAsUpdated();

        return items;
    }

    public void MarkItemServed(Guid itemId) => ChangeItem(itemId, i => i.MarkAsServed());
    public void UndoItemReady(Guid itemId) => ChangeItem(itemId, i => i.UndoReady());
    public void UndoItemServed(Guid itemId) => ChangeItem(itemId, i => i.UndoServed());
    public void CancelItem(Guid itemId) =>
        ChangeItem(itemId, i =>
        {
            EnsureBillStaysCovered(i, 0, "cancelled");
            i.Cancel();
        });

    public Payment AddPayment(
        decimal amount,
        PaymentMethod method,
        decimal tip,
        Guid receivedByUserId,
        DateTime utcNow,
        decimal? amountTendered = null)
    {
        EnsureOpen();

        if (amount > Balance)
            throw new DomainException($"The payment of {Money(amount)} is more than the open balance of {Money(Balance)}.");

        var payment = new Payment(Id, amount, method, tip, receivedByUserId, utcNow, amountTendered);
        _payments.Add(payment);
        MarkAsUpdated();
        return payment;
    }

    // Split by items: the guest pays exactly what the chosen items cost.
    public Payment AddPayment(
        IReadOnlyCollection<Guid> itemIds,
        PaymentMethod method,
        decimal tip,
        Guid receivedByUserId,
        DateTime utcNow,
        decimal? amountTendered = null)
    {
        EnsureOpen();

        if (itemIds.Count == 0)
            throw new DomainException("Choose at least one item to pay for.");

        var items = itemIds.Distinct().Select(GetItem).ToList();

        var paid = items.FirstOrDefault(i => i.IsPaid);
        if (paid is not null)
            throw new DomainException($"{paid.MenuItemName} has already been paid.");

        var cancelled = items.FirstOrDefault(i => i.Status == OrderItemStatus.Cancelled);
        if (cancelled is not null)
            throw new DomainException($"{cancelled.MenuItemName} was cancelled and can't be paid.");

        var payment = AddPayment(items.Sum(i => i.TotalPrice), method, tip, receivedByUserId, utcNow, amountTendered);

        foreach (var item in items)
            item.MarkPaid(payment.Id);

        return payment;
    }

    public void Close(int? tableNumber, IReadOnlyDictionary<Guid, string> staffNames)
    {
        EnsureOpen();

        if (_items.Any(i => i.IsActive))
            throw new DomainException("All items must be served or cancelled before the order can be closed.");

        if (!_items.Any(i => i.Status == OrderItemStatus.Served))
            throw new DomainException("Nothing was served on this order. Cancel it instead.");

        if (Balance > 0)
            throw new DomainException($"{Money(Balance)} is still open on this bill. Take the payment before closing the order.");

        KeepTableAndWaiter(tableNumber, staffNames);
        foreach (var payment in _payments)
            payment.KeepReceiverName(staffNames.GetValueOrDefault(payment.ReceivedByUserId));

        Status = OrderStatus.Closed;
        MarkAsUpdated();
    }

    public void Cancel(int? tableNumber, IReadOnlyDictionary<Guid, string> staffNames)
    {
        EnsureOpen();
        EnsureNoPayments("cancelled");

        if (_items.Any(i => i.Status is not (OrderItemStatus.Draft or OrderItemStatus.Cancelled)))
            throw new DomainException("Items have already been sent. Cancel them individually instead.");

        KeepTableAndWaiter(tableNumber, staffNames);
        Status = OrderStatus.Cancelled;
        MarkAsUpdated();
    }

    // Manager only: the guests left after items were sent, or the order was opened by mistake.
    public void Void(string reason, int? tableNumber, IReadOnlyDictionary<Guid, string> staffNames)
    {
        EnsureOpen();
        EnsureNoPayments("voided");

        if (string.IsNullOrWhiteSpace(reason))
            throw new DomainException("A reason is required to void an order.");

        foreach (var item in _items)
            item.Void();

        KeepTableAndWaiter(tableNumber, staffNames);
        VoidReason = reason.Trim();
        Status = OrderStatus.Cancelled;
        MarkAsUpdated();
    }

    // A settled or cancelled order is what its receipt shows, so it stays exactly as it is.
    private void KeepTableAndWaiter(int? tableNumber, IReadOnlyDictionary<Guid, string> staffNames)
    {
        ClosedTableNumber = tableNumber;
        ClosedWaiterName = WaiterId is { } waiterId ? staffNames.GetValueOrDefault(waiterId) : null;
    }

    public override void SoftDelete()
    {
        EnsureOpen();
        base.SoftDelete();
    }

    public override void Restore()
    {
        EnsureOpen();
        base.Restore();
    }

    private void ChangeItem(Guid itemId, Action<OrderItem> change)
    {
        EnsureOpen();
        change(GetItem(itemId));
        MarkAsUpdated();
    }

    private static void ValidateCourse(Course course)
    {
        if (!Enum.IsDefined(course))
            throw new DomainException("Unknown course");
    }

    private OrderItem GetItem(Guid itemId) =>
        _items.FirstOrDefault(i => i.Id == itemId)
            ?? throw new DomainException("Item not found on this order.");

    // The bill can never drop below what the guests have already paid.
    private void EnsureBillStaysCovered(OrderItem item, decimal newItemTotal, string change)
    {
        if (item.IsPaid)
            throw new DomainException($"{item.MenuItemName} has already been paid, so it can't be {change}. Refunds are not supported.");

        var currentItemTotal = item.Status == OrderItemStatus.Cancelled ? 0 : item.TotalPrice;
        var newTotal = TotalAmount - currentItemTotal + newItemTotal;

        if (newTotal < PaidAmount)
            throw new DomainException(
                $"{item.MenuItemName} can't be {change}: the bill would drop to {Money(newTotal)}, below the {Money(PaidAmount)} already paid.");
    }

    private void EnsureNoPayments(string action)
    {
        if (_payments.Count > 0)
            throw new DomainException($"This order has payments, so it can't be {action}. Refunds are not supported.");
    }

    private static string Money(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);

    private void EnsureOpen()
    {
        if (Status != OrderStatus.Opened)
            throw new DomainException("This order is no longer open.");
    }

    private static void ValidateOrderNumber(string orderNumber)
    {
        if (string.IsNullOrWhiteSpace(orderNumber))
            throw new DomainException("Order number cannot be empty");
    }

    private static void ValidateOrderType(
        OrderType type,
        Guid? tableId,
        Guid? waiterId,
        Guid? customerId,
        string? deliveryAddress)
    {
        switch (type)
        {
            case OrderType.DineIn:
                if (!tableId.HasValue)
                    throw new DomainException("Dine-in order requires a table");
                if (!waiterId.HasValue)
                    throw new DomainException("Dine-in order requires a waiter");
                break;

            case OrderType.Delivery:
                if (!customerId.HasValue)
                    throw new DomainException("Delivery order requires a customer");
                if (string.IsNullOrWhiteSpace(deliveryAddress))
                    throw new DomainException("Delivery order requires a delivery address");
                break;

            case OrderType.Takeaway:
                if (!customerId.HasValue)
                    throw new DomainException("Takeaway order requires a customer");
                break;
        }
    }
}