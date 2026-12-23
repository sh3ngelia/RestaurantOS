using RestaurantOS.Domain.Common;
using RestaurantOS.Domain.Enums;
using static RestaurantOS.Domain.Tests.TestData;

namespace RestaurantOS.Domain.Tests;

public class PaymentTests
{
    [Fact]
    public void AddPayment_PartOfTheBill_ReducesBalance()
    {
        var order = OrderWith(30m, 20m);

        order.AddPayment(20m, PaymentMethod.Card, 0m, WaiterId, Now);

        Assert.Equal(20m, order.PaidAmount);
        Assert.Equal(30m, order.Balance);
    }

    [Fact]
    public void AddPayment_WithTip_TipDoesNotCountTowardsBalance()
    {
        var order = OrderWith(30m);

        order.AddPayment(30m, PaymentMethod.Card, 5m, WaiterId, Now);

        Assert.Equal(0m, order.Balance);
        Assert.Equal(5m, order.TipAmount);
    }

    [Fact]
    public void AddPayment_MoreThanBalance_Throws()
    {
        var order = OrderWith(30m);
        order.AddPayment(20m, PaymentMethod.Card, 0m, WaiterId, Now);

        Assert.Throws<DomainException>(() => order.AddPayment(10.01m, PaymentMethod.Card, 0m, WaiterId, Now));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void AddPayment_AmountNotAboveZero_Throws(decimal amount)
    {
        var order = OrderWith(30m);

        Assert.Throws<DomainException>(() => order.AddPayment(amount, PaymentMethod.Card, 0m, WaiterId, Now));
    }

    [Fact]
    public void AddPayment_NegativeTip_Throws()
    {
        var order = OrderWith(30m);

        Assert.Throws<DomainException>(() => order.AddPayment(30m, PaymentMethod.Card, -1m, WaiterId, Now));
    }

    [Fact]
    public void AddPayment_CashWithAmountGiven_ChangeIsWhatIsLeft()
    {
        var order = OrderWith(27.40m);

        var payment = order.AddPayment(27.40m, PaymentMethod.Cash, 2.60m, WaiterId, Now, amountTendered: 50m);

        Assert.Equal(20m, payment.Change);
    }

    [Fact]
    public void AddPayment_CashGivenBelowAmountAndTip_Throws()
    {
        var order = OrderWith(27.40m);

        Assert.Throws<DomainException>(() =>
            order.AddPayment(27.40m, PaymentMethod.Cash, 2.60m, WaiterId, Now, amountTendered: 29.99m));
    }

    [Fact]
    public void AddPayment_CardWithAmountGiven_Throws()
    {
        var order = OrderWith(30m);

        Assert.Throws<DomainException>(() =>
            order.AddPayment(30m, PaymentMethod.Card, 0m, WaiterId, Now, amountTendered: 50m));
    }

    [Fact]
    public void AddPayment_ForItems_AmountIsSumOfThoseItems()
    {
        var order = OrderWith(12.50m, 8m, 30m);
        var chosen = order.Items.Where(i => i.UnitPrice < 30m).Select(i => i.Id).ToList();

        var payment = order.AddPayment(chosen, PaymentMethod.Card, 0m, WaiterId, Now);

        Assert.Equal(20.50m, payment.Amount);
        Assert.All(order.Items.Where(i => chosen.Contains(i.Id)), i => Assert.Equal(payment.Id, i.PaymentId));
    }

    [Fact]
    public void AddPayment_ItemAlreadyPaid_Throws()
    {
        var order = OrderWith(12.50m, 30m);
        var item = order.Items.First().Id;
        order.AddPayment([item], PaymentMethod.Card, 0m, WaiterId, Now);

        Assert.Throws<DomainException>(() => order.AddPayment([item], PaymentMethod.Cash, 0m, WaiterId, Now));
    }

    [Fact]
    public void AddPayment_CancelledItem_Throws()
    {
        var order = OrderWith(12.50m, 30m);
        var item = order.Items.First().Id;
        order.SendRound([], Now);
        order.CancelItem(item);

        Assert.Throws<DomainException>(() => order.AddPayment([item], PaymentMethod.Card, 0m, WaiterId, Now));
    }

    [Fact]
    public void Close_BalanceStillOpen_Throws()
    {
        var order = OrderWith(30m);
        ServeAll(order);
        order.AddPayment(20m, PaymentMethod.Card, 0m, WaiterId, Now);

        var ex = Assert.Throws<DomainException>(() => order.Close(4, StaffNames));

        Assert.Contains("10.00", ex.Message);
    }

    [Fact]
    public void Close_FullyPaid_ClosesOrder()
    {
        var order = OrderWith(30m, 12.50m);
        ServeAll(order);
        order.AddPayment(20m, PaymentMethod.Cash, 0m, WaiterId, Now);
        order.AddPayment(22.50m, PaymentMethod.Card, 4m, WaiterId, Now);

        order.Close(4, StaffNames);

        Assert.Equal(OrderStatus.Closed, order.Status);
    }

    [Fact]
    public void CancelItem_BillWouldDropBelowPaid_Throws()
    {
        var order = OrderWith(30m, 20m);
        order.AddPayment(40m, PaymentMethod.Card, 0m, WaiterId, Now);
        order.SendRound([], Now);

        var ex = Assert.Throws<DomainException>(() => order.CancelItem(order.Items.Last().Id));

        Assert.Contains("already paid", ex.Message);
    }

    [Fact]
    public void CancelItem_PaidByItem_Throws()
    {
        var order = OrderWith(30m, 20m);
        var item = order.Items.Last().Id;
        order.AddPayment([item], PaymentMethod.Card, 0m, WaiterId, Now);
        order.SendRound([], Now);

        var ex = Assert.Throws<DomainException>(() => order.CancelItem(item));

        Assert.Contains("already been paid", ex.Message);
    }

    [Fact]
    public void Cancel_OrderWithPayments_Throws()
    {
        var order = OrderWith(30m);
        order.AddPayment(10m, PaymentMethod.Cash, 0m, WaiterId, Now);

        Assert.Throws<DomainException>(() => order.Cancel(4, StaffNames));
    }

    [Fact]
    public void Void_OrderWithPayments_Throws()
    {
        var order = OrderWith(30m);
        order.SendRound([], Now);
        order.AddPayment(10m, PaymentMethod.Cash, 0m, WaiterId, Now);

        Assert.Throws<DomainException>(() => order.Void("Guests left", 4, StaffNames));
    }
}
