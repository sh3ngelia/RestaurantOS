using RestaurantOS.Domain.Common;
using RestaurantOS.Domain.Entities;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Application.Menu;

public static class MenuMappings
{
    public static MenuCategoryResponse ToResponse(this MenuCategory category) =>
        new(
            category.Id,
            category.Name,
            category.Description,
            category.DisplayOrder,
            category.IsActive,
            category.VatRate,
            category.DefaultCourse);

    public static MenuItemResponse ToResponse(this MenuItem item) =>
        new(
            item.Id,
            item.Name,
            item.Description,
            item.Price,
            item.CategoryId,
            item.Category?.Name ?? string.Empty,
            item.Category?.DefaultCourse ?? Courses.First,
            item.StationId,
            item.Station?.Name ?? string.Empty,
            item.Station?.Type ?? PreparationStation.Kitchen,
            item.IsAvailable,
            item.PreparationTimeInMinutes,
            item.Allergens.ToList(),
            item.OptionGroups
                .Select(g => new MenuItemOptionGroupResponse(
                    g.Id,
                    g.Name,
                    g.MinChoices,
                    g.MaxChoices,
                    g.Options.Select(o => o.ToResponse()).ToList()))
                .ToList());

    public static OptionGroupResponse ToResponse(this OptionGroup group) =>
        new(
            group.Id,
            group.Name,
            group.MinChoices,
            group.MaxChoices,
            group.DisplayOrder,
            group.Options.Select(o => o.ToResponse()).ToList(),
            group.MenuItems.Select(i => i.Name).ToList());

    public static MenuOptionResponse ToResponse(this MenuOption option) =>
        option.Side is { } side
            ? new(
                option.Id,
                side.Name,
                option.Surcharge,
                side.Allergens.ToList(),
                side.IsAvailable,
                new MenuOptionSide(side.Id, side.StationId, side.Station?.Name ?? string.Empty))
            : new(option.Id, option.Name ?? string.Empty, option.Surcharge, option.Allergens.ToList(), IsAvailable: true, Side: null);

    public static IReadOnlyList<Allergen> ToList(this Allergen allergens) =>
        Enum.GetValues<Allergen>()
            .Where(a => a != Allergen.None && allergens.HasFlag(a))
            .ToList();

    public static Allergen ToFlags(this IEnumerable<Allergen>? allergens) =>
        allergens?.Aggregate(Allergen.None, (combined, next) => combined | next) ?? Allergen.None;
}
