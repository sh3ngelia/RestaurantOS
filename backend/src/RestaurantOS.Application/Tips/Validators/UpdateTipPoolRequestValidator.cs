using FluentValidation;

namespace RestaurantOS.Application.Tips.Validators;

public class UpdateTipPoolRequestValidator : AbstractValidator<UpdateTipPoolRequest>
{
    public UpdateTipPoolRequestValidator()
    {
        RuleFor(x => x.ServicePercent).InclusiveBetween(0, 100);
        RuleFor(x => x.KitchenPercent).InclusiveBetween(0, 100);
        RuleFor(x => x.BarPercent).InclusiveBetween(0, 100);

        RuleFor(x => x.ServicePercent + x.KitchenPercent + x.BarPercent)
            .Equal(100).WithMessage("The shares must add up to 100%.")
            .OverridePropertyName("Shares");
    }
}
