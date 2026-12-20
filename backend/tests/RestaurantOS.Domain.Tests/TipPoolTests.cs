using RestaurantOS.Domain.Common;
using RestaurantOS.Domain.Entities;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Domain.Tests;

public class TipPoolTests
{
    private static readonly Guid Waiter1 = Guid.NewGuid();
    private static readonly Guid Waiter2 = Guid.NewGuid();
    private static readonly Guid Host = Guid.NewGuid();
    private static readonly Guid Cook = Guid.NewGuid();
    private static readonly Guid Bartender = Guid.NewGuid();

    [Fact]
    public void Split_EveryGroupTicked_SplitsBySharesThenEqually()
    {
        var pool = TipPool.WithDefaultShares();

        var shares = pool.Split(100m,
        [
            new(Waiter1, TipGroup.Service),
            new(Waiter2, TipGroup.Service),
            new(Cook, TipGroup.Kitchen),
            new(Bartender, TipGroup.Bar)
        ]);

        Assert.Equal([30m, 30m, 30m, 10m], shares.Select(s => s.Amount));
    }

    [Fact]
    public void Split_NobodyTickedInKitchen_ShareGoesToOthersInProportion()
    {
        var pool = TipPool.WithDefaultShares();

        var shares = pool.Split(70m, [new(Waiter1, TipGroup.Service), new(Bartender, TipGroup.Bar)]);

        Assert.Equal(60m, shares.Single(s => s.UserId == Waiter1).Amount);
        Assert.Equal(10m, shares.Single(s => s.UserId == Bartender).Amount);
    }

    [Fact]
    public void Split_RoundingRemainder_GoesToFirstPersonInGroup()
    {
        var pool = TipPool.WithDefaultShares();

        var shares = pool.Split(10m,
        [
            new(Waiter1, TipGroup.Service),
            new(Waiter2, TipGroup.Service),
            new(Host, TipGroup.Service)
        ]);

        Assert.Equal([3.34m, 3.33m, 3.33m], shares.Select(s => s.Amount));
    }

    [Fact]
    public void Split_SinglePerson_GetsAllTips()
    {
        var pool = TipPool.WithDefaultShares();

        var share = Assert.Single(pool.Split(12.34m, [new(Cook, TipGroup.Kitchen)]));

        Assert.Equal(12.34m, share.Amount);
    }

    [Fact]
    public void ChangeShares_NotAddingUpTo100_Throws()
    {
        var pool = TipPool.WithDefaultShares();

        Assert.Throws<DomainException>(() => pool.ChangeShares(60, 30, 20));
    }

    [Theory]
    [InlineData(UserRole.Waiter, TipGroup.Service)]
    [InlineData(UserRole.Host, TipGroup.Service)]
    [InlineData(UserRole.Kitchen, TipGroup.Kitchen)]
    [InlineData(UserRole.Bar, TipGroup.Bar)]
    [InlineData(UserRole.Manager, null)]
    [InlineData(UserRole.Accountant, null)]
    public void GroupOf_Role_MapsToTipGroup(UserRole role, TipGroup? expected)
    {
        Assert.Equal(expected, TipPool.GroupOf(role));
    }
}
