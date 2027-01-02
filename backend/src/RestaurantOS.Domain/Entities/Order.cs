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

    public int? CurrentCourse { get; private set; }

    public int? NextCourse => _items
        .Where(i => i.Status == OrderItemStatus.Held)
        .Min(i => (int?)i.Course);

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

    // A side without a surcharge has nothing to tax, so it must not add an empty line for its rate.
    public IReadOnlyList<VatLine> VatBreakdown() =>
        Vat.Breakdown(_items
            .Where(i => i.Status != OrderItemStatus.Cancelled && i.TotalPrice > 0)
            .Select(i => (i.VatRate, i.VatPercent, i.TotalPrice)));

    public IEnumerable<OrderItem> Dishes() => _items.Where(i => !i.IsSide);

    public IEnumerable<OrderItem> SidesOf(OrderItem dish) => _items.Where(i => i.ParentItemId == dish.Id);

    // Without a course the dish goes into its category's, or into the running one if that has already gone out.
    public OrderItem AddItem(
        MenuItem menuItem,
        int quantity,
        int? course = null,
        string? notes = null,
        int? seatNumber = null,
        IReadOnlyCollection<Guid>? optionIds = null)
    {
        EnsureOpen();
        EnsureAvailable(menuItem);
        if (course is { } number)
            Courses.Validate(number);
        var chosen = ChooseAvailable(menuItem, optionIds ?? []);

        var dish = new OrderItem(Id, NextLineNumber(), menuItem, quantity, course, notes, seatNumber);
        _items.Add(dish);
        CatchUp(dish);
        SetOptions(dish, chosen);
        MarkAsUpdated();
        return dish;
    }

    public void RemoveItem(Guid itemId)
    {
        EnsureOpen();
        var dish = GetDish(itemId, "removed");

        if (dish.Status != OrderItemStatus.Draft)
            throw new DomainException("Only items that have not been sent can be removed. Cancel the item instead.");

        EnsureBillStaysCovered(dish, 0, "removed");
        foreach (var item in WithSides(dish))
            _items.Remove(item);
        MarkAsUpdated();
    }

    public void UpdateItemQuantity(Guid itemId, int quantity) =>
        ChangeDish(itemId, "changed", dish =>
        {
            var items = WithSides(dish);
            EnsureBillStaysCovered(dish, items.Sum(i => i.UnitTotal) * quantity, "changed");
            foreach (var item in items)
                item.UpdateQuantity(quantity);
        });

    public void UpdateItem(Guid itemId, int quantity, int course, string? notes, int? seatNumber) =>
        ChangeDish(itemId, "changed", dish => Update(dish, quantity, course, notes, seatNumber, chosen: null));

    public void UpdateItem(
        Guid itemId,
        int quantity,
        int course,
        string? notes,
        int? seatNumber,
        MenuItem menuItem,
        IReadOnlyCollection<Guid> optionIds) =>
        ChangeDish(itemId, "changed", dish =>
        {
            if (menuItem.Id != dish.MenuItemId)
                throw new InvalidOperationException($"'{menuItem.Name}' is not the menu item of '{dish.MenuItemName}'.");

            // Unchanged options keep the surcharges they were ordered with, whatever the menu says now.
            var current = dish.Options.Select(o => o.OptionId).Concat(SidesOf(dish).Select(s => s.SideOptionId!.Value));
            var chosen = optionIds.ToHashSet().SetEquals(current) ? null : ChooseAvailable(menuItem, optionIds);
            Update(dish, quantity, course, notes, seatNumber, chosen);
        });

    public void MoveItems(IReadOnlyCollection<Guid> itemIds, int course)
    {
        EnsureOpen();
        Courses.Validate(course);

        foreach (var item in itemIds.Select(id => GetDish(id, "moved")).SelectMany(WithSides).ToList())
            item.MoveTo(course);

        MarkAsUpdated();
    }

    public void SendRound(IReadOnlyCollection<Guid> unavailableMenuItemIds, DateTime utcNow)
    {
        EnsureOpen();

        var drafts = _items.Where(i => i.Status == OrderItemStatus.Draft).ToList();
        if (drafts.Count == 0)
            throw new DomainException("There are no new items to send.");

        // An item can be 86'd after the waiter added it but before the round is sent.
        var soldOut = drafts.Where(i => unavailableMenuItemIds.Contains(i.MenuItemId)).ToList();
        if (soldOut.Count > 0)
        {
            var names = soldOut
                .Select(i => i.IsSide ? $"{i.MenuItemName} (side of {DishOf(i).MenuItemName})" : i.MenuItemName)
                .Distinct()
                .ToList();
            var them = names.Count == 1 ? "it" : "them";
            var fix = soldOut.Any(i => i.IsSide) ? $"Change or remove {them}" : $"Remove {them} from the order";
            throw new DomainException($"Sold out: {string.Join(", ", names)}. {fix} before sending.");
        }

        // The next course may have been fired since they were added.
        foreach (var item in drafts)
            CatchUp(item);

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

    // Returns the dish once all its parts are ready, so the waiter hears about it once.
    public OrderItem? MarkItemReady(Guid itemId, DateTime utcNow)
    {
        ChangeItem(itemId, i => i.MarkAsReady(utcNow));
        return CompleteDishes([GetItem(itemId)]).SingleOrDefault();
    }

    // Bumping a ticket. Anything that can't be ready yet, such as an item on hold, is left as it is.
    // Returns the dishes this completed.
    public IReadOnlyList<OrderItem> MarkItemsReady(IReadOnlyCollection<Guid> itemIds, DateTime utcNow)
    {
        EnsureOpen();
        var items = _items.Where(i => itemIds.Contains(i.Id) && i.IsInPreparation).ToList();

        foreach (var item in items)
            item.MarkAsReady(utcNow);

        if (items.Count > 0)
            MarkAsUpdated();

        return CompleteDishes(items);
    }

    // Returns the dish when the waiter had been told it was ready.
    public OrderItem? UndoItemReady(Guid itemId)
    {
        var complete = CompleteDishes([GetItem(itemId)]).SingleOrDefault();
        ChangeItem(itemId, i => i.UndoReady());
        return complete;
    }

    public void MarkItemServed(Guid itemId, DateTime utcNow) =>
        ChangeDish(itemId, "served", dish => WithSides(dish).ForEach(i => i.MarkAsServed(utcNow)));

    public void UndoItemServed(Guid itemId) =>
        ChangeDish(itemId, "set back to ready", dish => WithSides(dish).ForEach(i => i.UndoServed()));

    public void CancelItem(Guid itemId) =>
        ChangeDish(itemId, "cancelled", dish =>
        {
            EnsureBillStaysCovered(dish, 0, "cancelled");
            dish.Cancel();
            foreach (var side in SidesOf(dish))
                side.Void();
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

    // Split by items: the guest pays exactly what the chosen dishes cost, with their options and sides.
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

        var chosen = itemIds.Distinct().Select(GetItem).ToList();
        var dishes = chosen.Where(i => !i.IsSide).ToList();

        if (chosen.FirstOrDefault(i => i.IsSide && !dishes.Contains(DishOf(i))) is { } apart)
            throw NotOnItsOwn(apart, "paid");

        var items = dishes.SelectMany(WithSides).ToList();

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

    private void ChangeDish(Guid itemId, string action, Action<OrderItem> change)
    {
        EnsureOpen();
        change(GetDish(itemId, action));
        MarkAsUpdated();
    }

    private void Update(
        OrderItem dish,
        int quantity,
        int course,
        string? notes,
        int? seatNumber,
        IReadOnlyList<ChosenOption>? chosen)
    {
        Courses.Validate(course);

        var unitTotal = chosen is null
            ? WithSides(dish).Sum(i => i.UnitTotal)
            : dish.UnitPrice + chosen.Sum(c => c.Option.Surcharge);
        EnsureBillStaysCovered(dish, unitTotal * quantity, "changed");

        dish.Update(quantity, course, notes, seatNumber);
        foreach (var side in SidesOf(dish))
            side.Update(quantity, course, notes: null, seatNumber);

        if (chosen is not null)
            SetOptions(dish, chosen);
    }

    private void SetOptions(OrderItem dish, IReadOnlyList<ChosenOption> chosen)
    {
        dish.SetOptions(chosen);
        _items.RemoveAll(i => i.ParentItemId == dish.Id);

        foreach (var side in chosen.Where(c => c.Option.IsSide))
            _items.Add(new OrderItem(dish, NextLineNumber(), side.Option));
    }

    private static IReadOnlyList<ChosenOption> ChooseAvailable(MenuItem menuItem, IReadOnlyCollection<Guid> optionIds)
    {
        var chosen = menuItem.ChooseOptions(optionIds);

        foreach (var option in chosen.Select(c => c.Option).Where(o => o.IsSide))
            EnsureAvailable(option.Side
                ?? throw new InvalidOperationException($"An option of '{menuItem.Name}' was loaded without its side."));

        return chosen;
    }

    private static void EnsureAvailable(MenuItem menuItem)
    {
        if (!menuItem.IsAvailable)
            throw new DomainException($"{menuItem.Name} is not available right now.");
    }

    private int NextLineNumber() => (_items.Max(i => (int?)i.LineNumber) ?? 0) + 1;

    private List<OrderItem> WithSides(OrderItem dish) => [dish, .. SidesOf(dish)];

    private OrderItem DishOf(OrderItem item) => item.ParentItemId is { } dishId ? GetItem(dishId) : item;

    private OrderItem GetDish(Guid itemId, string action)
    {
        var item = GetItem(itemId);
        return item.IsSide ? throw NotOnItsOwn(item, action) : item;
    }

    private DomainException NotOnItsOwn(OrderItem side, string action) =>
        new($"{side.MenuItemName} comes with {DishOf(side).MenuItemName} and can't be {action} on its own.");

    private List<OrderItem> CompleteDishes(IEnumerable<OrderItem> items) =>
        items
            .Select(DishOf)
            .Distinct()
            .Where(dish => WithSides(dish).All(i => i.Status == OrderItemStatus.Ready))
            .ToList();

    // What goes out right away belongs to the running course, never to one the guests have already had.
    private void CatchUp(OrderItem item)
    {
        if (CurrentCourse is { } running && (item.FiresImmediately || item.Course < running))
            item.MoveTo(running);
    }

    private OrderItem GetItem(Guid itemId) =>
        _items.FirstOrDefault(i => i.Id == itemId)
            ?? throw new DomainException("Item not found on this order.");

    // The bill can never drop below what the guests have already paid.
    private void EnsureBillStaysCovered(OrderItem dish, decimal newDishTotal, string change)
    {
        if (dish.IsPaid)
            throw new DomainException($"{dish.MenuItemName} has already been paid, so it can't be {change}. Refunds are not supported.");

        var currentDishTotal = dish.Status == OrderItemStatus.Cancelled ? 0 : WithSides(dish).Sum(i => i.TotalPrice);
        var newTotal = TotalAmount - currentDishTotal + newDishTotal;

        if (newTotal < PaidAmount)
            throw new DomainException(
                $"{dish.MenuItemName} can't be {change}: the bill would drop to {Money(newTotal)}, below the {Money(PaidAmount)} already paid.");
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