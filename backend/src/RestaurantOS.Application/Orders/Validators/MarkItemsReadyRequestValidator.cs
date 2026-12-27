using FluentValidation;

namespace RestaurantOS.Application.Orders.Validators;

public class MarkItemsReadyRequestValidator : AbstractValidator<MarkItemsReadyRequest>
{
    public MarkItemsReadyRequestValidator()
    {
        RuleFor(x => x.ItemIds)
            .NotEmpty().WithMessage("Choose at least one item.");
    }
}
