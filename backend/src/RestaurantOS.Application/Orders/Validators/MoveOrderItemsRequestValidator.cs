using FluentValidation;
using RestaurantOS.Domain.Common;

namespace RestaurantOS.Application.Orders.Validators;

public class MoveOrderItemsRequestValidator : AbstractValidator<MoveOrderItemsRequest>
{
    public MoveOrderItemsRequestValidator()
    {
        RuleFor(x => x.ItemIds)
            .NotEmpty().WithMessage("Choose at least one item.");

        RuleFor(x => x.Course)
            .InclusiveBetween(Courses.First, Courses.Last).WithMessage($"Course must be between {Courses.First} and {Courses.Last}.");
    }
}
