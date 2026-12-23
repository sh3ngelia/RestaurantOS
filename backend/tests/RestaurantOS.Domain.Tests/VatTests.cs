using RestaurantOS.Domain.Billing;
using RestaurantOS.Domain.Enums;
using static RestaurantOS.Domain.Tests.TestData;

namespace RestaurantOS.Domain.Tests;

public class VatTests
{
    [Fact]
    public void AddItem_DrinkCategory_SnapshotsStandardRate()
    {
        var order = DineInOrder();

        var item = order.AddItem(Dish("Saperavi", 8m, Bar(), VatRate.Standard), 1, Course.Course2);

        Assert.Equal(VatRate.Standard, item.VatRate);
        Assert.Equal(19m, item.VatPercent);
    }

    [Fact]
    public void AddItem_CategoryRateChangesLater_ItemKeepsItsRate()
    {
        var order = DineInOrder();
        var wine = Dish("Saperavi", 8m, Bar(), VatRate.Standard);
        var item = order.AddItem(wine, 1, Course.Course2);

        wine.Category.Update("Drinks", null, 1, VatRate.Reduced, Course.Course1);

        Assert.Equal(VatRate.Standard, item.VatRate);
        Assert.Equal(19m, item.VatPercent);
    }

    [Fact]
    public void VatBreakdown_MixedRates_RoundsOncePerRate()
    {
        var order = DineInOrder();
        var kitchen = Kitchen();
        for (var i = 0; i < 3; i++)
            order.AddItem(Dish("Khinkali", 2.80m, kitchen), 1, Course.Course2);
        order.AddItem(Dish("Lemonade", 4m, Bar(), VatRate.Standard), 3, Course.Course2);

        var lines = order.VatBreakdown();

        Assert.Equal(
            [
                new VatLine(VatRate.Reduced, 7m, 7.85m, 0.55m, 8.40m),
                new VatLine(VatRate.Standard, 19m, 10.08m, 1.92m, 12.00m)
            ],
            lines);
    }

    [Fact]
    public void VatBreakdown_CancelledItem_IsLeftOut()
    {
        var order = DineInOrder();
        var soup = order.AddItem(Dish("Soup", 8m, Kitchen()), 1, Course.Course2);
        order.AddItem(Dish("Lemonade", 4m, Bar(), VatRate.Standard), 1, Course.Course2);
        order.SendRound([], Now);

        order.CancelItem(soup.Id);

        Assert.Equal(VatRate.Standard, Assert.Single(order.VatBreakdown()).Rate);
    }
}
