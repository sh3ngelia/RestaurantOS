using RestaurantOS.Domain.Entities;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Domain.Tests;

internal static class TestData
{
    public static Station Kitchen() => new("Kitchen", PreparationStation.Kitchen, firesImmediately: false, displayOrder: 1);

    public static Station Bar() => new("Bar", PreparationStation.Bar, firesImmediately: true, displayOrder: 2);

    public static MenuItem Dish(string name, decimal price, Station station)
    {
        var dish = new MenuItem(name, null, price, Guid.NewGuid(), station.Id, preparationTimeInMinutes: 10);

        typeof(MenuItem).GetProperty(nameof(MenuItem.Station))!.SetValue(dish, station);

        return dish;
    }

    public static Order DineInOrder() =>
        new("T-001", OrderType.DineIn, tableId: Guid.NewGuid(), waiterId: Guid.NewGuid());
}
