using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Application.Menu;

// UsedBy names the dishes that offer this group.
public record OptionGroupResponse(
    Guid Id,
    string Name,
    int MinChoices,
    int MaxChoices,
    int DisplayOrder,
    IReadOnlyList<MenuOptionResponse> Options,
    IReadOnlyList<string> UsedBy);

// The groups of one dish, as the waiter sees them.
public record MenuItemOptionGroupResponse(
    Guid Id,
    string Name,
    int MinChoices,
    int MaxChoices,
    IReadOnlyList<MenuOptionResponse> Options);

// Side is set on a prepared side. Name, allergens and availability are then those of its menu item.
public record MenuOptionResponse(
    Guid Id,
    string Name,
    decimal Surcharge,
    IReadOnlyList<Allergen> Allergens,
    bool IsAvailable,
    MenuOptionSide? Side);

public record MenuOptionSide(Guid MenuItemId, Guid StationId, string StationName);

public record SaveOptionGroupRequest(
    string Name,
    int MinChoices,
    int MaxChoices,
    int DisplayOrder,
    IReadOnlyList<SaveMenuOptionRequest> Options);

// Options are kept in the order of the list. Id is set for the ones that are already in the group.
public record SaveMenuOptionRequest(
    Guid? Id,
    string? Name,
    decimal Surcharge,
    IReadOnlyList<Allergen>? Allergens = null,
    Guid? SideMenuItemId = null);
