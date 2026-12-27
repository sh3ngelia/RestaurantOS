using RestaurantOS.Domain.Common;
using RestaurantOS.Domain.Entities;
using RestaurantOS.Domain.Enums;
using static RestaurantOS.Domain.Tests.TestData;

namespace RestaurantOS.Domain.Tests;

public class OrderTests
{
    private static readonly Dictionary<string, Action<Order>> Changes = new()
    {
        ["add an item"] = o => o.AddItem(Dish("Pkhali", 8.50m, Kitchen()), 1, Course.Course2),
        ["remove an item"] = o => o.RemoveItem(o.Items.First().Id),
        ["change a quantity"] = o => o.UpdateItemQuantity(o.Items.First().Id, 2),
        ["change an item"] = o => o.UpdateItem(o.Items.First().Id, 1, Course.Course1, null, null),
        ["bump items"] = o => o.MarkItemsReady([o.Items.First().Id], Now),
        ["cancel an item"] = o => o.CancelItem(o.Items.First().Id),
        ["send a round"] = o => o.SendRound([], Now),
        ["undo ready"] = o => o.UndoItemReady(o.Items.First().Id),
        ["undo served"] = o => o.UndoItemServed(o.Items.First().Id),
        ["take a payment"] = o => o.AddPayment(1m, PaymentMethod.Cash, 0m, WaiterId, Now),
        ["pay by items"] = o => o.AddPayment([o.Items.First().Id], PaymentMethod.Card, 0m, WaiterId, Now),
        ["void it"] = o => o.Void("Guests left", 4, StaffNames),
        ["delete it"] = o => o.SoftDelete(),
        ["restore it"] = o => o.Restore(),
        ["delete an item"] = o => o.Items.First().SoftDelete(),
        ["delete a payment"] = o => o.Payments.First().SoftDelete()
    };

    public static TheoryData<string> ChangeNames()
    {
        var names = new TheoryData<string>();
        foreach (var name in Changes.Keys)
            names.Add(name);
        return names;
    }

    [Theory]
    [MemberData(nameof(ChangeNames))]
    public void ClosedOrder_AnyChange_Throws(string change)
    {
        var order = OrderWith(30m);
        ServeAll(order);
        order.AddPayment(30m, PaymentMethod.Card, 0m, WaiterId, Now);
        order.Close(4, StaffNames);

        Assert.Throws<DomainException>(() => Changes[change](order));
    }

    [Theory]
    [InlineData(nameof(MenuItem.Station))]
    [InlineData(nameof(MenuItem.Category))]
    public void AddItem_RelatedDataNotLoaded_Throws(string property)
    {
        var order = DineInOrder();
        var dish = Dish("Khinkali", 10m, Kitchen());
        typeof(MenuItem).GetProperty(property)!.SetValue(dish, null);

        var error = Assert.Throws<InvalidOperationException>(() => order.AddItem(dish, 1, Course.Course1));

        Assert.Contains(property, error.Message);
    }

    [Fact]
    public void AddItem_NewItem_IsDraftUntilSent()
    {
        var order = DineInOrder();
        var dish = Dish("Khachapuri", 12.50m, Kitchen());

        var item = order.AddItem(dish, 2, Course.Course2);

        Assert.Equal(OrderItemStatus.Draft, item.Status);
        Assert.Equal(25.00m, order.TotalAmount);
    }

    [Fact]
    public void AddItem_SoldOutItem_Throws()
    {
        var order = DineInOrder();
        var dish = Dish("Khachapuri", 12.50m, Kitchen());
        dish.MakeUnavailable();

        Assert.Throws<DomainException>(() => order.AddItem(dish, 1, Course.Course2));
    }

    [Fact]
    public void SendRound_StarterAndMain_MainIsHeld()
    {
        var order = DineInOrder();
        var kitchen = Kitchen();
        var starter = order.AddItem(Dish("Soup", 8m, kitchen), 1, Course.Course1);
        var main = order.AddItem(Dish("Steak", 30m, kitchen), 1, Course.Course2);

        order.SendRound([], Now);

        Assert.Equal(OrderItemStatus.Pending, starter.Status);
        Assert.Equal(OrderItemStatus.Held, main.Status);
    }

    [Fact]
    public void SendRound_BarItem_FiresImmediately()
    {
        var order = DineInOrder();
        order.AddItem(Dish("Soup", 8m, Kitchen()), 1, Course.Course1);
        var drink = order.AddItem(Dish("Wine", 9m, Bar()), 1, Course.Course2);

        order.SendRound([], Now);

        Assert.Equal(OrderItemStatus.Pending, drink.Status);
    }

    [Fact]
    public void FireNextCourse_HeldMains_BecomePending()
    {
        var order = DineInOrder();
        var kitchen = Kitchen();
        order.AddItem(Dish("Soup", 8m, kitchen), 1, Course.Course1);
        var main = order.AddItem(Dish("Steak", 30m, kitchen), 1, Course.Course2);
        order.SendRound([], Now);

        order.FireNextCourse(Now);

        Assert.Equal(OrderItemStatus.Pending, main.Status);
        Assert.Equal(Course.Course2, order.CurrentCourse);
    }

    [Fact]
    public void FireNextCourse_CoursesLeftOut_SkipsToNextHeldCourse()
    {
        var order = DineInOrder();
        var kitchen = Kitchen();
        order.AddItem(Dish("Soup", 8m, kitchen), 1, Course.Course1);
        var fish = order.AddItem(Dish("Trout", 24m, kitchen), 1, Course.Course3);
        var cheese = order.AddItem(Dish("Cheese", 11m, kitchen), 1, Course.Course6);
        order.SendRound([], Now);

        order.FireNextCourse(Now);

        Assert.Equal(Course.Course3, order.CurrentCourse);
        Assert.Equal(OrderItemStatus.Pending, fish.Status);
        Assert.Equal(OrderItemStatus.Held, cheese.Status);
    }

    [Fact]
    public void NextCourse_SeveralHeld_IsTheOneFiredNext()
    {
        var order = DineInOrder();
        var kitchen = Kitchen();
        order.AddItem(Dish("Soup", 8m, kitchen), 1, Course.Course1);
        order.AddItem(Dish("Cheese", 11m, kitchen), 1, Course.Course4);
        order.AddItem(Dish("Trout", 24m, kitchen), 1, Course.Course2);
        order.SendRound([], Now);
        var next = order.NextCourse;

        order.FireNextCourse(Now);

        Assert.Equal((Course.Course2, Course.Course2), (next, order.CurrentCourse));
        Assert.Equal(Course.Course4, order.NextCourse);
    }

    [Fact]
    public void NextCourse_NothingHeld_IsNull()
    {
        var order = OrderWith(30m);
        order.SendRound([], Now);

        Assert.Null(order.NextCourse);
    }

    [Fact]
    public void FireNextCourse_NothingHeld_Throws()
    {
        var order = OrderWith(30m);
        order.SendRound([], Now);

        Assert.Throws<DomainException>(() => order.FireNextCourse(Now));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    public void AddItem_CourseOutsideOneToSix_Throws(int course)
    {
        var order = DineInOrder();

        Assert.Throws<DomainException>(() => order.AddItem(Dish("Steak", 30m, Kitchen()), 1, (Course)course));
    }

    [Fact]
    public void SendRound_SecondSend_IsRoundTwoWithItsOwnTime()
    {
        var order = OrderWith(30m);
        var first = order.Items.Single();
        order.SendRound([], Now);
        var second = order.AddItem(Dish("Fries", 4.50m, Kitchen()), 1, Course.Course2);

        order.SendRound([], Now.AddMinutes(25));

        Assert.Equal((1, Now), (first.RoundNumber, first.SentAt));
        Assert.Equal((2, Now.AddMinutes(25)), (second.RoundNumber, second.SentAt));
    }

    [Fact]
    public void AddItem_NotSentYet_HasNoRound()
    {
        var order = OrderWith(30m);

        Assert.Null(order.Items.Single().RoundNumber);
    }

    [Fact]
    public void FireNextCourse_HeldItem_StaysInItsRound()
    {
        var order = DineInOrder();
        var kitchen = Kitchen();
        order.AddItem(Dish("Soup", 8m, kitchen), 1, Course.Course1);
        var main = order.AddItem(Dish("Steak", 30m, kitchen), 1, Course.Course2);
        order.SendRound([], Now);
        order.AddItem(Dish("Fries", 4.50m, kitchen), 1, Course.Course1);
        order.SendRound([], Now.AddMinutes(5));

        order.FireNextCourse(Now.AddMinutes(20));

        Assert.Equal((1, Now), (main.RoundNumber, main.SentAt));
    }

    [Fact]
    public void SendRound_ItemSoldOutAfterAdding_Throws()
    {
        var order = DineInOrder();
        var dish = Dish("Khachapuri", 12.50m, Kitchen());
        order.AddItem(dish, 1, Course.Course2);

        var ex = Assert.Throws<DomainException>(() => order.SendRound([dish.Id], Now));

        Assert.Contains("Khachapuri", ex.Message);
    }

    [Fact]
    public void UpdateItem_NotSentYet_ReplacesCourseNotesAndSeat()
    {
        var order = DineInOrder();
        var item = order.AddItem(Dish("Khinkali", 10m, Kitchen()), 1, Course.Course1, "Extra pepper", seatNumber: 2);

        order.UpdateItem(item.Id, 3, Course.Course2, null, 4);

        Assert.Equal((3, Course.Course2, null, 4), (item.Quantity, item.Course, item.Notes, item.SeatNumber));
    }

    [Fact]
    public void UpdateItem_AlreadySent_Throws()
    {
        var order = OrderWith(30m);
        order.SendRound([], Now);

        Assert.Throws<DomainException>(() => order.UpdateItem(order.Items.Single().Id, 1, Course.Course3, null, null));
    }

    [Fact]
    public void MarkItemsReady_StartedWaitingAndHeldItems_LeavesTheHeldOne()
    {
        var order = DineInOrder();
        var kitchen = Kitchen();
        var started = order.AddItem(Dish("Soup", 8m, kitchen), 1, Course.Course1);
        var waiting = order.AddItem(Dish("Salad", 9m, kitchen), 1, Course.Course1);
        var held = order.AddItem(Dish("Steak", 30m, kitchen), 1, Course.Course2);
        order.SendRound([], Now);
        order.StartItem(started.Id);

        var ready = order.MarkItemsReady([started.Id, waiting.Id, held.Id], Now);

        Assert.Equal([started, waiting], ready);
        Assert.Equal(OrderItemStatus.Held, held.Status);
    }

    [Fact]
    public void MarkItemServed_NeverMarkedReady_HasNoReadyTime()
    {
        var order = OrderWith(30m);
        var item = order.Items.Single();
        order.SendRound([], Now);

        order.MarkItemServed(item.Id, Now);

        Assert.Equal(OrderItemStatus.Served, item.Status);
        Assert.Null(item.ReadyAt);
    }

    [Fact]
    public void MarkItemServed_CourseNotFired_Throws()
    {
        var order = DineInOrder();
        var kitchen = Kitchen();
        order.AddItem(Dish("Soup", 8m, kitchen), 1, Course.Course1);
        var held = order.AddItem(Dish("Steak", 30m, kitchen), 1, Course.Course2);
        order.SendRound([], Now);

        Assert.Throws<DomainException>(() => order.MarkItemServed(held.Id, Now));
    }

    [Fact]
    public void UndoItemReady_ReadyItem_IsInProgressWithoutReadyTime()
    {
        var order = OrderWith(30m);
        var item = order.Items.Single();
        order.SendRound([], Now);
        order.MarkItemReady(item.Id, Now.AddMinutes(12));

        order.UndoItemReady(item.Id);

        Assert.Equal(OrderItemStatus.InProgress, item.Status);
        Assert.Null(item.ReadyAt);
    }

    [Fact]
    public void UndoItemReady_ServedItem_Throws()
    {
        var order = OrderWith(30m);
        ServeAll(order);

        Assert.Throws<DomainException>(() => order.UndoItemReady(order.Items.Single().Id));
    }

    [Fact]
    public void UndoItemServed_ServedItem_IsReadyWithItsReadyTime()
    {
        var order = OrderWith(30m);
        var item = order.Items.Single();
        order.SendRound([], Now);
        order.MarkItemReady(item.Id, Now.AddMinutes(12));
        order.MarkItemServed(item.Id, Now);

        order.UndoItemServed(item.Id);

        Assert.Equal((OrderItemStatus.Ready, Now.AddMinutes(12)), (item.Status, item.ReadyAt));
    }

    [Fact]
    public void UndoItemServed_ReadyItem_Throws()
    {
        var order = OrderWith(30m);
        var item = order.Items.Single();
        order.SendRound([], Now);
        order.MarkItemReady(item.Id, Now);

        Assert.Throws<DomainException>(() => order.UndoItemServed(item.Id));
    }

    [Fact]
    public void Close_ItemNotServed_Throws()
    {
        var order = DineInOrder();
        order.AddItem(Dish("Steak", 30m, Kitchen()), 1, Course.Course2);
        order.SendRound([], Now);

        Assert.Throws<DomainException>(() => order.Close(4, StaffNames));
    }

    [Fact]
    public void Void_ReadyItem_IsCancelled_ServedStays()
    {
        var order = DineInOrder();
        var kitchen = Kitchen();
        var served = order.AddItem(Dish("Soup", 8m, kitchen), 1, Course.Course2);
        var ready = order.AddItem(Dish("Steak", 30m, kitchen), 1, Course.Course2);
        order.SendRound([], Now);
        order.MarkItemReady(served.Id, Now);
        order.MarkItemServed(served.Id, Now);
        order.MarkItemReady(ready.Id, Now);

        order.Void("Guests left", 4, StaffNames);

        Assert.Equal(OrderItemStatus.Served, served.Status);
        Assert.Equal(OrderItemStatus.Cancelled, ready.Status);
        Assert.Equal(OrderStatus.Cancelled, order.Status);
    }

    [Fact]
    public void Cancel_OpenOrder_KeepsTableAndWaiter()
    {
        var order = OrderWith(30m);

        order.Cancel(4, StaffNames);

        Assert.Equal((4, "Lukas Weber"), (order.ClosedTableNumber, order.ClosedWaiterName));
    }

    [Fact]
    public void Void_OpenOrder_KeepsTableAndWaiter()
    {
        var order = OrderWith(30m);
        order.SendRound([], Now);

        order.Void("Guests left", 4, StaffNames);

        Assert.Equal((4, "Lukas Weber"), (order.ClosedTableNumber, order.ClosedWaiterName));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void AddItem_InvalidQuantity_Throws(int quantity)
    {
        var order = DineInOrder();
        var dish = Dish("Steak", 30m, Kitchen());

        Assert.Throws<DomainException>(() => order.AddItem(dish, quantity, Course.Course2));
    }
}
