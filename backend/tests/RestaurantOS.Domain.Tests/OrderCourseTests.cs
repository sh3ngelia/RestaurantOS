using RestaurantOS.Domain.Common;
using RestaurantOS.Domain.Entities;
using RestaurantOS.Domain.Enums;
using static RestaurantOS.Domain.Tests.TestData;

namespace RestaurantOS.Domain.Tests;

public class OrderCourseTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(21)]
    public void AddItem_CourseOutsideOneToTwenty_Throws(int course)
    {
        var order = DineInOrder();

        Assert.Throws<DomainException>(() => order.AddItem(Dish("Steak", 30m, Kitchen()), 1, course));
    }

    [Fact]
    public void FireNextCourse_NineCourses_FiresThemInOrder()
    {
        var order = SentOrder(Enumerable.Range(1, 9).ToArray());
        var fired = new List<int?>();

        while (order.NextCourse is not null)
        {
            order.FireNextCourse(Now);
            fired.Add(order.CurrentCourse);
        }

        Assert.Equal([2, 3, 4, 5, 6, 7, 8, 9], fired);
    }

    [Fact]
    public void AddItem_WithoutACourse_GoesIntoItsDefaultCourse()
    {
        var order = DineInOrder();

        var dessert = order.AddItem(Dish("Churchkhela", 6m, Kitchen(), course: 3), 1);

        Assert.Equal(3, dessert.Course);
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 2)]
    [InlineData(3, 3)]
    public void AddItem_CourseTwoRunning_JoinsItUnlessItsOwnCourseIsStillToCome(int defaultCourse, int expected)
    {
        var order = SentOrder(1, 2);
        order.FireNextCourse(Now);

        var added = order.AddItem(Dish("Fries", 4.50m, Kitchen(), course: defaultCourse), 1);

        Assert.Equal(expected, added.Course);
    }

    [Fact]
    public void SendRound_AddedToTheRunningCourse_IsFired()
    {
        var order = SentOrder(1, 2);
        var added = order.AddItem(Dish("Fries", 4.50m, Kitchen()), 1);

        order.SendRound([], Now);

        Assert.Equal((1, OrderItemStatus.Pending), (added.Course, added.Status));
    }

    [Fact]
    public void SendRound_NewCourse_WaitsUntilItIsFired()
    {
        var order = SentOrder(1);
        var added = order.AddItem(Dish("Cheese", 11m, Kitchen()), 1, 2);

        order.SendRound([], Now);

        Assert.Equal((OrderItemStatus.Held, 2), (added.Status, order.NextCourse));
    }

    [Fact]
    public void SendRound_EveryCourseDone_StartsTheLastOneAgain()
    {
        var order = SentOrder(1);
        ServeSent(order);
        var added = order.AddItem(Dish("Fries", 4.50m, Kitchen()), 1);

        order.SendRound([], Now);

        Assert.Equal((1, OrderItemStatus.Pending), (added.Course, added.Status));
    }

    [Fact]
    public void SendRound_CourseOvertakenSinceAdding_JoinsTheRunningCourse()
    {
        var order = SentOrder(1, 3);
        var added = order.AddItem(Dish("Fries", 4.50m, Kitchen()), 1, 2);
        order.FireNextCourse(Now);

        order.SendRound([], Now);

        Assert.Equal((3, OrderItemStatus.Pending), (added.Course, added.Status));
    }

    [Fact]
    public void AddItem_DrinkForALaterCourse_JoinsTheRunningCourse()
    {
        var order = SentOrder(1, 2);

        var drink = order.AddItem(Dish("Chacha", 5m, Bar(), course: 3), 1);

        Assert.Equal(1, drink.Course);
    }

    [Fact]
    public void AddItem_JoinsTheRunningCourse_SidesFollowTheirDish()
    {
        var mash = Dish("Mash", 5m, Kitchen());
        var steak = Steak(SideGroup((mash, 0m)));
        var order = SentOrder(1, 2);
        order.FireNextCourse(Now);

        var dish = order.AddItem(steak, 1, optionIds: Pick(steak, "Mash"));

        Assert.Equal(2, Assert.Single(order.SidesOf(dish)).Course);
    }

    [Fact]
    public void MoveItems_DishesWithSides_AllGoIntoTheChosenCourse()
    {
        var mash = Dish("Mash", 5m, Kitchen());
        var steak = Steak(SideGroup((mash, 0m)));
        var order = SentOrder(1);
        var first = order.AddItem(steak, 1, optionIds: Pick(steak, "Mash"));
        var second = order.AddItem(Dish("Fries", 4.50m, Kitchen()), 1);

        order.MoveItems([first.Id, second.Id], 2);

        Assert.Equal([1, 2, 2, 2], order.Items.Select(i => i.Course));
    }

    [Fact]
    public void MoveItems_AlreadySent_Throws()
    {
        var order = SentOrder(1, 2);

        Assert.Throws<DomainException>(() => order.MoveItems([order.Items.Last().Id], 3));
    }

    private static Order SentOrder(params int[] courses)
    {
        var order = DineInOrder();

        foreach (var course in courses)
            order.AddItem(Dish($"Dish {course}", 10m, Kitchen()), 1, course);

        order.SendRound([], Now);
        return order;
    }

    private static void ServeSent(Order order)
    {
        foreach (var item in order.Items)
            order.MarkItemServed(item.Id, Now);
    }
}
