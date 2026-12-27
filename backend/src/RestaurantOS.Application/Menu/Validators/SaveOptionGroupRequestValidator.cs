using FluentValidation;

namespace RestaurantOS.Application.Menu.Validators;

public class SaveOptionGroupRequestValidator : AbstractValidator<SaveOptionGroupRequest>
{
    private const int MaxOptions = 30;

    public SaveOptionGroupRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Group name is required.")
            .MaximumLength(100);

        RuleFor(x => x.MinChoices)
            .GreaterThanOrEqualTo(0).WithMessage("The minimum cannot be negative.");

        RuleFor(x => x.MaxChoices)
            .InclusiveBetween(1, MaxOptions).WithMessage($"The maximum must be between 1 and {MaxOptions}.")
            .GreaterThanOrEqualTo(x => x.MinChoices).WithMessage("The maximum cannot be lower than the minimum.");

        RuleFor(x => x.DisplayOrder)
            .GreaterThanOrEqualTo(0);

        RuleFor(x => x.Options)
            .NotEmpty().WithMessage("Add at least one option.")
            .Must(options => options is null || options.Count <= MaxOptions).WithMessage($"A group can have at most {MaxOptions} options.");

        RuleForEach(x => x.Options).ChildRules(option =>
        {
            option.RuleFor(o => o.Name)
                .NotEmpty().When(o => o.SideMenuItemId is null).WithMessage("Option name is required.")
                .MaximumLength(100);

            option.RuleFor(o => o.Surcharge)
                .GreaterThanOrEqualTo(0).WithMessage("The surcharge cannot be negative.")
                .PrecisionScale(10, 2, true).WithMessage("The surcharge must be in whole cents.");

            option.RuleForEach(o => o.Allergens)
                .IsInEnum().WithMessage("Unknown allergen.");
        });
    }
}
