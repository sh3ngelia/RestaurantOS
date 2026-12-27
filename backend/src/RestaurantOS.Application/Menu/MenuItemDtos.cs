using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Application.Menu;

public record MenuItemResponse(
    Guid Id,
    string Name,
    string? Description,
    decimal Price,
    Guid CategoryId,
    string CategoryName,
    Course DefaultCourse,
    Guid StationId,
    string StationName,
    PreparationStation StationType,
    bool IsAvailable,
    int PreparationTimeInMinutes,
    IReadOnlyList<Allergen> Allergens,
    IReadOnlyList<MenuItemOptionGroupResponse> OptionGroups);

public record CreateMenuItemRequest(
    string Name,
    string? Description,
    decimal Price,
    Guid CategoryId,
    Guid StationId,
    int PreparationTimeInMinutes,
    IReadOnlyList<Allergen>? Allergens,
    IReadOnlyList<Guid>? OptionGroupIds = null);

// Without OptionGroupIds the dish keeps the groups it has.
public record UpdateMenuItemRequest(
    string Name,
    string? Description,
    decimal Price,
    Guid CategoryId,
    Guid StationId,
    int PreparationTimeInMinutes,
    IReadOnlyList<Allergen>? Allergens,
    IReadOnlyList<Guid>? OptionGroupIds = null);

public record ChangePriceRequest(decimal NewPrice);

public record SetAvailabilityRequest(bool IsAvailable);