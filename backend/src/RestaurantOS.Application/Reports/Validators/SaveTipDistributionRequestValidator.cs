using FluentValidation;

namespace RestaurantOS.Application.Reports.Validators;

public class SaveTipDistributionRequestValidator : AbstractValidator<SaveTipDistributionRequest>
{
    public SaveTipDistributionRequestValidator()
    {
        RuleFor(x => x.Staff)
            .NotEmpty().WithMessage("Choose who worked before saving the tips.");

        RuleForEach(x => x.Staff).ChildRules(person =>
            person.RuleFor(p => p.Amount)
                .GreaterThanOrEqualTo(0).WithMessage("Tip amounts can't be negative.")
                .PrecisionScale(10, 2, true).WithMessage("Tip amounts can't have more than two decimals."));
    }
}
