using RestaurantOS.Domain.Common;
using RestaurantOS.Domain.Entities;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Domain.Tests;

public class TipDistributionTests
{
    private static readonly StaffTip Waiter = new(Guid.NewGuid(), "Lukas Weber", TipGroup.Service, 60m);
    private static readonly StaffTip Cook = new(Guid.NewGuid(), "Mia Schulz", TipGroup.Kitchen, 30m);
    private static readonly StaffTip Bartender = new(Guid.NewGuid(), "Tom Becker", TipGroup.Bar, 10m);

    [Fact]
    public void Save_CalculatedAmounts_NothingEditedByHand()
    {
        var distribution = Save(100m, Waiter, Cook, Bartender);

        Assert.False(distribution.HasManualEdits);
        Assert.Equal([60m, 30m, 10m], distribution.Lines.Select(l => l.Amount));
    }

    [Fact]
    public void Save_AmountsMovedBetweenTwoPeople_MarksOnlyThemAsEdited()
    {
        var distribution = Save(100m, Waiter with { Amount = 55m }, Cook with { Amount = 35m }, Bartender);

        Assert.Equal([true, true, false], distribution.Lines.Select(l => l.EditedByHand));
    }

    [Theory]
    [InlineData(59.99)]
    [InlineData(60.01)]
    public void Save_NotExactlyTheDaysTips_Throws(decimal waiterAmount)
    {
        Assert.Throws<DomainException>(() => Save(100m, Waiter with { Amount = waiterAmount }, Cook, Bartender));
    }

    [Fact]
    public void Save_NegativeAmount_Throws()
    {
        Assert.Throws<DomainException>(() => Save(100m, Waiter with { Amount = 110m }, Bartender with { Amount = -10m }));
    }

    [Fact]
    public void Save_FractionOfACent_Throws()
    {
        Assert.Throws<DomainException>(() => Save(100m, Waiter with { Amount = 69.995m }, Cook with { Amount = 30.005m }));
    }

    [Fact]
    public void Save_SamePersonTwice_Throws()
    {
        Assert.Throws<DomainException>(() => Save(100m, Waiter, Cook, Waiter with { Amount = 10m }));
    }

    [Fact]
    public void Save_DayWithoutTips_Throws()
    {
        Assert.Throws<DomainException>(() => Save(0m, Waiter with { Amount = 0m }));
    }

    private static TipDistribution Save(decimal total, params StaffTip[] staff) =>
        new(new DateOnly(2026, 12, 15), total, TipPool.WithDefaultShares(), staff, Guid.NewGuid(), "Clara Fischer", TestData.Now);
}
