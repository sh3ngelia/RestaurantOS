using FluentValidation;

namespace RestaurantOS.Application.Orders.Validators;

public class VoidOrderRequestValidator : AbstractValidator<VoidOrderRequest>
{
    public VoidOrderRequestValidator()
    {
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("A reason is required.")
            .MaximumLength(500);
    }
}
