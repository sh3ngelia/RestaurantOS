using RestaurantOS.Domain.Common;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Application.Menu;

public record MenuCategoryResponse(
    Guid Id,
    string Name,
    string? Description,
    int DisplayOrder,
    bool IsActive,
    VatRate VatRate,
    int DefaultCourse);

public record CreateMenuCategoryRequest(
    string Name,
    string? Description,
    int DisplayOrder,
    VatRate VatRate = VatRate.Reduced,
    int DefaultCourse = Courses.First);

public record UpdateMenuCategoryRequest(string Name, string? Description, int DisplayOrder, VatRate VatRate, int DefaultCourse);