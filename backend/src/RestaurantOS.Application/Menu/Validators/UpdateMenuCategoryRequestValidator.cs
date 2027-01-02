using FluentValidation;
using RestaurantOS.Domain.Common;

namespace RestaurantOS.Application.Menu.Validators;

public class UpdateMenuCategoryRequestValidator : AbstractValidator<UpdateMenuCategoryRequest>
{
    public UpdateMenuCategoryRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Category name is required.")
            .MaximumLength(100);

        RuleFor(x => x.Description)
            .MaximumLength(500);

        RuleFor(x => x.DisplayOrder)
            .GreaterThanOrEqualTo(0);

        RuleFor(x => x.VatRate)
            .IsInEnum().WithMessage("Invalid VAT rate.");

        RuleFor(x => x.DefaultCourse)
            .InclusiveBetween(Courses.First, Courses.Last).WithMessage($"Course must be between {Courses.First} and {Courses.Last}.");
    }
}