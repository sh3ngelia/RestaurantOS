using FluentValidation;

namespace RestaurantOS.Application.Reservations.Validators;

public class RescheduleReservationRequestValidator : AbstractValidator<RescheduleReservationRequest>
{
    public RescheduleReservationRequestValidator(TimeProvider timeProvider)
    {
        RuleFor(x => x.ReservationTime)
            .Must(time => time > timeProvider.GetUtcNow()).WithMessage("Reservation time must be in the future.");
    }
}