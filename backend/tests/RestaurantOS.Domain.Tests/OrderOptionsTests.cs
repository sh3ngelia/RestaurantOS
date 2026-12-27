using RestaurantOS.Domain.Billing;
using RestaurantOS.Domain.Common;
using RestaurantOS.Domain.Entities;
using RestaurantOS.Domain.Enums;
using static RestaurantOS.Domain.Tests.TestData;

namespace RestaurantOS.Domain.Tests;

public class OrderOptionsTests
{
    private readonly MenuItem _mash = Dish("Truffle Mash", 7m, Kitchen());
    private readonly MenuItem _wine = Dish("Saperavi", 8m, Bar(), VatRate.Standard);
    private readonly MenuItem _steak;
    private readonly Order _order = DineInOrder();

    public OrderOptionsTests()
    {
        _steak = Steak(Doneness(), Sauces(), SideGroup((_mash, 2.50m), (_wine, 4m)));
    }

    [Fact]
    public void AddItem_WithOptions_KeepsThemWhenTheMenuChanges()
    {
        var dish = AddSteak("Medium", "Pepper Sauce", "Truffle Mash");

        var sauces = _steak.OptionGroups[1];
        sauces.Update("Sauce", 0, 2, 2, [new OptionDetails(sauces.Options[0].Id, "Green Pepper Sauce", 9m)]);
        _mash.Update("Mash", null, 9m, _mash.CategoryId, _mash.StationId, 5, Allergen.Celery);

        Assert.Equal([("Medium", 0m, Allergen.None), ("Pepper Sauce", 2.50m, Allergen.Milk)], dish.Options.Select(o => (o.Name, o.Surcharge, o.Allergens)));
        var side = _order.SidesOf(dish).Single();
        Assert.Equal(("Truffle Mash", 2.50m, Allergen.None), (side.MenuItemName, side.UnitPrice, side.Allergens));
    }

    [Fact]
    public void AddItem_WithSide_SideFollowsItsDish()
    {
        var dish = _order.AddItem(_steak, 2, Course.Course3, "No salt", seatNumber: 4, Pick(_steak, "Medium", "Truffle Mash"));

        var side = _order.SidesOf(dish).Single();

        Assert.Equal((2, Course.Course3, 4, null), (side.Quantity, side.Course, side.SeatNumber, side.Notes));
        Assert.Equal(_mash.StationId, side.StationId);
    }

    [Fact]
    public void AddItem_RequiredChoiceMissing_AddsNothing()
    {
        Assert.Throws<DomainException>(() => AddSteak("Medium"));

        Assert.Empty(_order.Items);
    }

    [Fact]
    public void AddItem_SoldOutSide_ThrowsNamingTheSide()
    {
        _mash.MakeUnavailable();

        var error = Assert.Throws<DomainException>(() => AddSteak("Medium", "Truffle Mash"));

        Assert.Contains("Truffle Mash", error.Message);
        Assert.Empty(_order.Items);
    }

    [Fact]
    public void TotalAmount_TwoPortions_CountsEverySurchargeTwice()
    {
        _order.AddItem(_steak, 2, Course.Course2, optionIds: Pick(_steak, "Rare", "Pepper Sauce", "Truffle Mash"));

        Assert.Equal(2 * (30m + 2.50m + 2.50m), _order.TotalAmount);
    }

    [Fact]
    public void VatBreakdown_SideWithAnotherRate_TaxesOnlyItsSurchargeAtThatRate()
    {
        AddSteak("Medium", "Pepper Sauce", "Saperavi");

        Assert.Equal(
            [VatLine.FromGross(VatRate.Reduced, 7m, 32.50m), VatLine.FromGross(VatRate.Standard, 19m, 4m)],
            _order.VatBreakdown());
    }

    [Fact]
    public void VatBreakdown_SideWithoutSurcharge_AddsNoLine()
    {
        var steak = Steak(SideGroup((_wine, 0m)));
        _order.AddItem(steak, 1, Course.Course2, optionIds: Pick(steak, "Saperavi"));

        Assert.Equal(VatRate.Reduced, Assert.Single(_order.VatBreakdown()).Rate);
    }

    [Fact]
    public void UpdateItem_OtherOptions_ReplacesInstructionsAndSide()
    {
        var dish = AddSteak("Medium", "Pepper Sauce", "Truffle Mash");

        _order.UpdateItem(dish.Id, 2, Course.Course3, null, 1, _steak, Pick(_steak, "Rare", "Saperavi"));

        var side = _order.SidesOf(dish).Single();
        Assert.Equal(["Rare"], dish.Options.Select(o => o.Name));
        Assert.Equal(("Saperavi", 2, Course.Course3), (side.MenuItemName, side.Quantity, side.Course));
        Assert.Equal(2 * 34m, _order.TotalAmount);
    }

    [Fact]
    public void UpdateItem_SameOptions_KeepsTheOldSurcharge()
    {
        var dish = AddSteak("Medium", "Pepper Sauce", "Truffle Mash");
        var chosen = Pick(_steak, "Medium", "Pepper Sauce", "Truffle Mash");
        var sauces = _steak.OptionGroups[1];
        sauces.Update("Sauce", 0, 2, 2, [new OptionDetails(sauces.Options[0].Id, "Pepper Sauce", 9m)]);

        _order.UpdateItem(dish.Id, 1, Course.Course2, null, null, _steak, chosen);

        Assert.Equal(35m, _order.TotalAmount);
    }

    [Fact]
    public void UpdateItem_AlreadySent_KeepsTheOptions()
    {
        var dish = SendSteak("Medium", "Truffle Mash");

        Assert.Throws<DomainException>(() =>
            _order.UpdateItem(dish.Id, 1, Course.Course2, null, null, _steak, Pick(_steak, "Rare", "Truffle Mash")));

        Assert.Equal("Medium", Assert.Single(dish.Options).Name);
    }

    [Fact]
    public void UpdateItemQuantity_DishWithSide_ChangesBoth()
    {
        var dish = AddSteak("Medium", "Truffle Mash");

        _order.UpdateItemQuantity(dish.Id, 3);

        Assert.Equal([3, 3], _order.Items.Select(i => i.Quantity));
    }

    [Fact]
    public void RemoveItem_DishWithSide_RemovesBoth()
    {
        var dish = AddSteak("Medium", "Truffle Mash");

        _order.RemoveItem(dish.Id);

        Assert.Empty(_order.Items);
    }

    [Theory]
    [InlineData("change")]
    [InlineData("quantity")]
    [InlineData("remove")]
    [InlineData("cancel")]
    [InlineData("serve")]
    [InlineData("pay")]
    public void Side_OnItsOwn_Throws(string action)
    {
        var side = _order.SidesOf(AddSteak("Medium", "Truffle Mash")).Single().Id;
        if (action is "cancel" or "serve")
            _order.SendRound([], Now);

        Action attempt = action switch
        {
            "change" => () => _order.UpdateItem(side, 1, Course.Course3, null, null),
            "quantity" => () => _order.UpdateItemQuantity(side, 2),
            "remove" => () => _order.RemoveItem(side),
            "cancel" => () => _order.CancelItem(side),
            "serve" => () => _order.MarkItemServed(side, Now),
            _ => () => _order.AddPayment([side], PaymentMethod.Card, 0m, WaiterId, Now)
        };

        Assert.Contains("Rib Eye", Assert.Throws<DomainException>(attempt).Message);
    }

    [Fact]
    public void SendRound_SideSoldOutAfterAdding_ThrowsNamingTheSide()
    {
        AddSteak("Medium", "Truffle Mash");

        var error = Assert.Throws<DomainException>(() => _order.SendRound([_mash.Id], Now));

        Assert.Contains("Truffle Mash (side of Rib Eye)", error.Message);
    }

    [Fact]
    public void FireNextCourse_SideFromTheBar_WaitsForItsDish()
    {
        _order.AddItem(Dish("Soup", 8m, Kitchen()), 1, Course.Course1);
        var dish = AddSteak("Medium", "Saperavi");
        var side = _order.SidesOf(dish).Single();
        _order.SendRound([], Now);
        var sent = (dish.Status, side.Status);

        _order.FireNextCourse(Now.AddMinutes(20));

        Assert.Equal((OrderItemStatus.Held, OrderItemStatus.Held), sent);
        Assert.Equal((Now.AddMinutes(20), Now.AddMinutes(20)), (dish.FiredAt, side.FiredAt));
    }

    [Fact]
    public void MarkItemReady_OnlyTheLastPart_CompletesTheDish()
    {
        var dish = SendSteak("Medium", "Truffle Mash");
        var side = _order.SidesOf(dish).Single();

        var first = _order.MarkItemReady(side.Id, Now);
        var second = _order.MarkItemReady(dish.Id, Now);

        Assert.Equal((null, dish), (first, second));
    }

    [Fact]
    public void MarkItemsReady_SideStillMissing_CompletesNothing()
    {
        var dish = SendSteak("Medium", "Truffle Mash");

        Assert.Empty(_order.MarkItemsReady([dish.Id], Now));
    }

    [Fact]
    public void UndoItemReady_OnePart_TakesTheWholeDishBackOnce()
    {
        var dish = SendSteak("Medium", "Truffle Mash");
        var side = _order.SidesOf(dish).Single();
        _order.MarkItemsReady([dish.Id, side.Id], Now);

        var first = _order.UndoItemReady(side.Id);
        var second = _order.UndoItemReady(dish.Id);

        Assert.Equal((dish, null), (first, second));
    }

    [Fact]
    public void MarkItemServed_Dish_ServesItsSideAtTheSameTime()
    {
        var dish = SendSteak("Medium", "Truffle Mash");

        _order.MarkItemServed(dish.Id, Now.AddMinutes(15));

        Assert.All(_order.Items, i => Assert.Equal((OrderItemStatus.Served, Now.AddMinutes(15)), (i.Status, i.ServedAt)));
    }

    [Fact]
    public void UndoItemServed_Dish_IsReadyWithItsSideAndWithoutServedTime()
    {
        var dish = SendSteak("Medium", "Truffle Mash");
        _order.MarkItemServed(dish.Id, Now);

        _order.UndoItemServed(dish.Id);

        Assert.All(_order.Items, i => Assert.Equal((OrderItemStatus.Ready, null), (i.Status, i.ServedAt)));
    }

    [Fact]
    public void CancelItem_SideAlreadyReady_CancelsBoth()
    {
        var dish = SendSteak("Medium", "Truffle Mash");
        _order.MarkItemReady(_order.SidesOf(dish).Single().Id, Now);

        _order.CancelItem(dish.Id);

        Assert.All(_order.Items, i => Assert.Equal(OrderItemStatus.Cancelled, i.Status));
        Assert.Equal(0m, _order.TotalAmount);
    }

    [Fact]
    public void AddPayment_ForADish_PaysItsOptionsAndSide()
    {
        var dish = AddSteak("Medium", "Pepper Sauce", "Truffle Mash");
        _order.AddItem(Dish("Soup", 8m, Kitchen()), 1, Course.Course1);

        var payment = _order.AddPayment([dish.Id], PaymentMethod.Card, 0m, WaiterId, Now);

        Assert.Equal(35m, payment.Amount);
        Assert.True(_order.SidesOf(dish).Single().IsPaid);
    }

    private OrderItem AddSteak(params string[] options) =>
        _order.AddItem(_steak, 1, Course.Course2, optionIds: Pick(_steak, options));

    private OrderItem SendSteak(params string[] options)
    {
        var dish = AddSteak(options);
        _order.SendRound([], Now);
        return dish;
    }
}
