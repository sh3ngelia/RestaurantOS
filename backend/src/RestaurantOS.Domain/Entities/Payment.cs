using RestaurantOS.Domain.Common;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Domain.Entities;

public class Payment : BaseEntity
{
    public Guid OrderId { get; private set; }
    public decimal Amount { get; private set; }
    public decimal Tip { get; private set; }
    public PaymentMethod Method { get; private set; }
    public Guid ReceivedByUserId { get; private set; }
    public string? ReceivedByName { get; private set; }
    public DateTime PaidAt { get; private set; }
    public decimal? AmountTendered { get; private set; }

    private Payment() { }

    internal Payment(
        Guid orderId,
        decimal amount,
        PaymentMethod method,
        decimal tip,
        Guid receivedByUserId,
        DateTime utcNow,
        decimal? amountTendered)
    {
        if (amount <= 0)
            throw new DomainException("Payment amount must be greater than zero");
        if (tip < 0)
            throw new DomainException("Tip cannot be negative");
        if (!IsWholeCents(amount) || !IsWholeCents(tip) || (amountTendered is { } given && !IsWholeCents(given)))
            throw new DomainException("Amounts must be in whole cents");
        if (!Enum.IsDefined(method))
            throw new DomainException("Unknown payment method");
        if (receivedByUserId == Guid.Empty)
            throw new DomainException("A payment needs the staff member who received it");
        if (amountTendered.HasValue && method != PaymentMethod.Cash)
            throw new DomainException("Only cash payments have an amount given");
        if (amountTendered < amount + tip)
            throw new DomainException("The cash given does not cover the amount and the tip");

        OrderId = orderId;
        Amount = amount;
        Method = method;
        Tip = tip;
        ReceivedByUserId = receivedByUserId;
        PaidAt = utcNow;
        AmountTendered = amountTendered;
    }

    public decimal? Change => AmountTendered - Amount - Tip;

    internal void KeepReceiverName(string? name) => ReceivedByName = name;

    public override void SoftDelete() => throw new DomainException("A payment can't be deleted. Refunds are not supported.");

    public override void Restore() => throw new DomainException("A payment can't be deleted. Refunds are not supported.");

    private static bool IsWholeCents(decimal amount) => decimal.Round(amount, 2) == amount;
}
