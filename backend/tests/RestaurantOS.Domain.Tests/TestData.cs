using RestaurantOS.Domain.Entities;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Domain.Tests;

internal static class TestData
{
    public static readonly DateTime Now = new(2026, 12, 15, 18, 0, 0, DateTimeKind.Utc);

    public static readonly Guid WaiterId = Guid.NewGuid();

    public static readonly IReadOnlyDictionary<Guid, string> StaffNames = new Dictionary<Guid, string> { [WaiterId] = "Lukas Weber" };

    public static Station Kitchen() => new("Kitchen", PreparationStation.Kitchen, firesImmediately: false, displayOrder: 1);

    public static Station Bar() => new("Bar", PreparationStation.Bar, firesImmediately: true, displayOrder: 2);

    public static MenuItem Dish(string name, decimal price, Station station, VatRate vatRate = VatRate.Reduced)
    {
        var category = new MenuCategory(vatRate == VatRate.Standard ? "Drinks" : "Food", null, 1, vatRate, Course.Course1);
        var dish = new MenuItem(name, null, price, category.Id, station.Id, preparationTimeInMinutes: 10);

        typeof(MenuItem).GetProperty(nameof(MenuItem.Station))!.SetValue(dish, station);
        typeof(MenuItem).GetProperty(nameof(MenuItem.Category))!.SetValue(dish, category);

        return dish;
    }

    public static Order DineInOrder() =>
        new("T-001", OrderType.DineIn, tableId: Guid.NewGuid(), waiterId: WaiterId);

    public static Order OrderWith(params decimal[] prices)
    {
        var order = DineInOrder();
        var kitchen = Kitchen();

        foreach (var price in prices)
            order.AddItem(Dish($"Dish {price}", price, kitchen), 1, Course.Course2);

        return order;
    }

    public static OptionGroup Doneness() =>
        new("Doneness", 1, 1, 1, [new OptionDetails(null, "Medium", 0m), new OptionDetails(null, "Rare", 0m)]);

    public static OptionGroup Sauces() =>
        new("Sauce", 0, 2, 2,
        [
            new OptionDetails(null, "Pepper Sauce", 2.50m, Allergen.Milk),
            new OptionDetails(null, "Tkemali", 2m),
            new OptionDetails(null, "Walnut Sauce", 3m, Allergen.Nuts)
        ]);

    public static OptionGroup SideGroup(params (MenuItem Side, decimal Surcharge)[] sides)
    {
        var group = new OptionGroup("Side", 1, 1, 3, sides.Select(s => new OptionDetails(null, null, s.Surcharge, SideId: s.Side.Id)).ToList());

        foreach (var option in group.Options)
            typeof(MenuOption).GetProperty(nameof(MenuOption.Side))!.SetValue(option, sides.Single(s => s.Side.Id == option.SideId).Side);

        return group;
    }

    public static MenuItem Steak(params OptionGroup[] groups)
    {
        var steak = Dish("Rib Eye", 30m, Kitchen());
        steak.SetOptionGroups(groups);
        return steak;
    }

    // The ids of options by name, or by the name of the side's menu item.
    public static Guid[] Pick(MenuItem dish, params string[] names) =>
        dish.OptionGroups.SelectMany(g => g.Options).Where(o => names.Contains(o.Name ?? o.Side!.Name)).Select(o => o.Id).ToArray();

    public static void ServeAll(Order order)
    {
        order.SendRound([], Now);

        foreach (var item in order.Items)
            order.MarkItemReady(item.Id, Now);
        foreach (var dish in order.Dishes())
            order.MarkItemServed(dish.Id, Now);
    }

    public static Reservation StaffReservation(DateTime reservationTime) =>
        new(Guid.NewGuid(), "Nino", "0176 1234567", 2, reservationTime, Now, createdByUserId: Guid.NewGuid());
}
