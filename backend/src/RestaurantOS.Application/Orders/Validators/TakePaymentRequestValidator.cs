using FluentValidation;
using RestaurantOS.Domain.Enums;

namespace RestaurantOS.Application.Orders.Validators;

public class TakePaymentRequestValidator : AbstractValidator<TakePaymentRequest>
{
    public TakePaymentRequestValidator()
    {
        RuleFor(x => x.Amount)
            .NotNull().When(x => x.ItemIds is not { Count: > 0 })
            .WithMessage("Enter an amount or choose the items to pay for.");

        RuleFor(x => x.Amount)
            .Null().When(x => x.ItemIds is { Count: > 0 })
            .WithMessage("Pay either an amount or items, not both.");

        RuleFor(x => x.Amount!.Value)
            .GreaterThan(0).WithMessage("The amount must be greater than zero.")
            .PrecisionScale(10, 2, true).WithMessage("The amount must be in whole cents.")
            .OverridePropertyName(nameof(TakePaymentRequest.Amount))
            .When(x => x.Amount.HasValue);

        RuleForEach(x => x.ItemIds)
            .NotEmpty().WithMessage("Item is required.");

        RuleFor(x => x.Method)
            .IsInEnum().WithMessage("Invalid payment method.");

        RuleFor(x => x.Tip)
            .GreaterThanOrEqualTo(0).WithMessage("The tip cannot be negative.")
            .PrecisionScale(10, 2, true).WithMessage("The tip must be in whole cents.");

        RuleFor(x => x.AmountTendered)
            .Null().When(x => x.Method != PaymentMethod.Cash)
            .WithMessage("Only cash payments have an amount given.");

        RuleFor(x => x.AmountTendered!.Value)
            .GreaterThanOrEqualTo(x => (x.Amount ?? 0) + x.Tip).WithMessage("The cash given does not cover the amount and the tip.")
            .PrecisionScale(10, 2, true).WithMessage("The cash given must be in whole cents.")
            .OverridePropertyName(nameof(TakePaymentRequest.AmountTendered))
            .When(x => x.AmountTendered.HasValue);
    }
}
