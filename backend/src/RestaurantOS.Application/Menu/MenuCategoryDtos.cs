using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Application.Menu;

public record MenuCategoryResponse(
    Guid Id,
    string Name,
    string? Description,
    int DisplayOrder,
    bool IsActive,
    VatRate VatRate);

public record CreateMenuCategoryRequest(string Name, string? Description, int DisplayOrder, VatRate VatRate = VatRate.Reduced);
public record UpdateMenuCategoryRequest(string Name, string? Description, int DisplayOrder, VatRate VatRate);