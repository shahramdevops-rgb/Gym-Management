using FluentValidation;

using Gym.Domain.Bookings;
using Gym.Domain.Coaching;

namespace Gym.Application.Bookings.RequestMySchedule;

/// <summary>Shape only, and a size the request cannot exceed; the pick's own rules are the Domain's.</summary>
public sealed class RequestMyScheduleValidator : AbstractValidator<RequestMyScheduleCommand>
{
    public RequestMyScheduleValidator()
    {
        RuleFor(command => command.Slots)
            .Cascade(CascadeMode.Stop)
            .NotNull()
            .Must(slots => slots.Count <= TrainerLink.MaxSelfPickPerWeek)
            .WithErrorCode(BookingErrors.SelfPickTooMany.Code).WithMessage(BookingErrors.SelfPickTooMany.Description);

        RuleForEach(command => command.Slots).NotNull();
    }
}
