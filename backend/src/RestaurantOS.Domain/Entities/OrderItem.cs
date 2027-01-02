using RestaurantOS.Domain.Billing;
using RestaurantOS.Domain.Common;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Domain.Entities;

public class OrderItem : BaseEntity
{
    public Guid OrderId { get; private set; }
    public int LineNumber { get; private set; }

    // Only on a prepared side: the dish it belongs to and the option it was picked as.
    public Guid? ParentItemId { get; private set; }
    public Guid? SideOptionId { get; private set; }

    public Guid MenuItemId { get; private set; }
    public MenuItem MenuItem { get; private set; } = null!;

    // Snapshot — შეკვეთის მომენტისას
    public string MenuItemName { get; private set; } = string.Empty;
    public decimal UnitPrice { get; private set; }
    public Allergen Allergens { get; private set; }
    public VatRate VatRate { get; private set; }
    // The percentage is kept too, so old receipts stay correct if a rate changes.
    public decimal VatPercent { get; private set; }

    private readonly List<OrderItemOption> _options = new();
    public IReadOnlyList<OrderItemOption> Options => _options.AsReadOnly();

    // სადგური — ასევე snapshot
    public Guid StationId { get; private set; }
    public string StationName { get; private set; } = string.Empty;
    public PreparationStation StationType { get; private set; }
    public bool FiresImmediately { get; private set; }

    public int Course { get; private set; }
    public int Quantity { get; private set; }
    public int? SeatNumber { get; private set; }
    public string? Notes { get; private set; }
    public OrderItemStatus Status { get; private set; }
    public Guid? PaymentId { get; private set; }

    // Firing a held item later doesn't change these: it stays in the round it was sent with.
    public int? RoundNumber { get; private set; }
    public DateTime? SentAt { get; private set; }

    // სამზარეულოს ტაიმერებისა და სტატისტიკისთვის
    public DateTime? FiredAt { get; private set; }
    public DateTime? ReadyAt { get; private set; }
    public DateTime? ServedAt { get; private set; }

    private OrderItem() { } // EF Core

    internal OrderItem(Guid orderId, int lineNumber, MenuItem menuItem, int quantity, int? course, string? notes, int? seatNumber)
    {
        ValidateQuantity(quantity);
        ValidateSeatNumber(seatNumber);

        // A missing Include is a programming error, not a broken business rule, so no DomainException.
        if (menuItem.Station is null)
            throw new InvalidOperationException($"Menu item '{menuItem.Name}' was loaded without its Station.");
        if (menuItem.Category is null)
            throw new InvalidOperationException($"Menu item '{menuItem.Name}' was loaded without its Category.");

        OrderId = orderId;
        LineNumber = lineNumber;
        MenuItemId = menuItem.Id;
        MenuItemName = menuItem.Name;
        UnitPrice = menuItem.Price;
        Allergens = menuItem.Allergens;
        VatRate = menuItem.Category.VatRate;
        VatPercent = Vat.PercentOf(VatRate);

        StationId = menuItem.StationId;
        StationName = menuItem.Station.Name;
        StationType = menuItem.Station.Type;
        FiresImmediately = menuItem.Station.FiresImmediately;

        Course = course ?? menuItem.Category.DefaultCourse;
        Quantity = quantity;
        Notes = notes;
        SeatNumber = seatNumber;
        Status = OrderItemStatus.Draft;
    }

    internal OrderItem(OrderItem dish, int lineNumber, MenuOption option)
        : this(dish.OrderId, lineNumber, option.Side!, dish.Quantity, dish.Course, notes: null, dish.SeatNumber)
    {
        ParentItemId = dish.Id;
        SideOptionId = option.Id;
        UnitPrice = option.Surcharge;
        // They go out together, so a side from the bar waits for its dish.
        FiresImmediately = dish.FiresImmediately;
    }

    // One portion with its instructions, but without its sides.
    public decimal UnitTotal => UnitPrice + _options.Sum(o => o.Surcharge);

    public decimal TotalPrice => UnitTotal * Quantity;

    public bool IsSide => ParentItemId.HasValue;

    public bool IsActive => Status is not (OrderItemStatus.Served or OrderItemStatus.Cancelled);

    public bool IsPaid => PaymentId.HasValue;

    // Fired and not finished: what the kitchen or bar is working on.
    public bool IsInPreparation => Status is OrderItemStatus.Pending or OrderItemStatus.InProgress;

    // Lines change only through their order, which refuses once it is closed.
    public override void SoftDelete() => throw new DomainException("Remove or cancel the item on its order instead.");

    public override void Restore() => throw new DomainException("Remove or cancel the item on its order instead.");

    internal void UpdateQuantity(int quantity)
    {
        if (Status != OrderItemStatus.Draft)
            throw new DomainException("Quantity can only be changed before the item is sent.");

        ValidateQuantity(quantity);
        Quantity = quantity;
        MarkAsUpdated();
    }

    internal void Update(int quantity, int course, string? notes, int? seatNumber)
    {
        if (Status != OrderItemStatus.Draft)
            throw new DomainException("An item can only be changed before it is sent.");

        ValidateQuantity(quantity);
        ValidateSeatNumber(seatNumber);

        Quantity = quantity;
        Course = course;
        Notes = notes;
        SeatNumber = seatNumber;
        MarkAsUpdated();
    }

    internal void MoveTo(int course)
    {
        if (Status != OrderItemStatus.Draft)
            throw new DomainException($"{MenuItemName} has already been sent, so it stays in its course.");

        Course = course;
        MarkAsUpdated();
    }

    internal void SetOptions(IEnumerable<ChosenOption> chosen)
    {
        _options.Clear();
        _options.AddRange(chosen.Where(c => !c.Option.IsSide).Select(c => new OrderItemOption(c)));
        MarkAsUpdated();
    }

    internal void Send(int roundNumber, bool fireNow, DateTime utcNow)
    {
        if (Status != OrderItemStatus.Draft)
            throw new DomainException("Only new items can be sent.");

        RoundNumber = roundNumber;
        SentAt = utcNow;

        if (fireNow)
        {
            Fire(utcNow);
            return;
        }

        Status = OrderItemStatus.Held;
        MarkAsUpdated();
    }

    internal void Fire(DateTime utcNow)
    {
        if (Status is not (OrderItemStatus.Draft or OrderItemStatus.Held))
            throw new DomainException("Only new or held items can be fired.");

        Status = OrderItemStatus.Pending;
        FiredAt = utcNow;
        MarkAsUpdated();
    }

    internal void StartPreparation()
    {
        if (Status != OrderItemStatus.Pending)
            throw new DomainException("Only fired items can be started.");

        Status = OrderItemStatus.InProgress;
        MarkAsUpdated();
    }

    internal void MarkAsReady(DateTime utcNow)
    {
        if (!IsInPreparation)
            throw new DomainException("Only fired or in-progress items can be marked as ready.");

        Status = OrderItemStatus.Ready;
        ReadyAt = utcNow;
        MarkAsUpdated();
    }

    // Kitchens that work from printed tickets never mark items ready. ReadyAt stays empty then, which keeps
    // the item out of the ticket times.
    internal void MarkAsServed(DateTime utcNow)
    {
        if (Status is not (OrderItemStatus.Pending or OrderItemStatus.InProgress or OrderItemStatus.Ready))
            throw new DomainException("Only items that were fired to the kitchen or bar can be served.");

        Status = OrderItemStatus.Served;
        ServedAt = utcNow;
        MarkAsUpdated();
    }

    internal void UndoReady()
    {
        if (Status != OrderItemStatus.Ready)
            throw new DomainException("Only ready items can be set back to in progress.");

        Status = OrderItemStatus.InProgress;
        ReadyAt = null;
        MarkAsUpdated();
    }

    internal void UndoServed()
    {
        if (Status != OrderItemStatus.Served)
            throw new DomainException("Only served items can be set back to ready.");

        Status = OrderItemStatus.Ready;
        ServedAt = null;
        MarkAsUpdated();
    }

    internal void Cancel()
    {
        if (Status is OrderItemStatus.Ready or OrderItemStatus.Served or OrderItemStatus.Cancelled)
            throw new DomainException("Ready, served or cancelled items cannot be cancelled.");

        Status = OrderItemStatus.Cancelled;
        MarkAsUpdated();
    }

    internal void MarkPaid(Guid paymentId)
    {
        PaymentId = paymentId;
        MarkAsUpdated();
    }

    // Used when a manager voids the whole order, and for the sides of a cancelled dish:
    // Ready items are cancelled too, Served items stay on record.
    internal void Void()
    {
        if (Status is OrderItemStatus.Served or OrderItemStatus.Cancelled)
            return;

        Status = OrderItemStatus.Cancelled;
        MarkAsUpdated();
    }

    private static void ValidateQuantity(int quantity)
    {
        if (quantity <= 0)
            throw new DomainException("Quantity must be greater than zero");
    }

    private static void ValidateSeatNumber(int? seatNumber)
    {
        if (seatNumber.HasValue && seatNumber.Value <= 0)
            throw new DomainException("Seat number must be greater than zero");
    }
}