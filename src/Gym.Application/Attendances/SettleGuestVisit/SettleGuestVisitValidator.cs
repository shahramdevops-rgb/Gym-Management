using FluentValidation;

using Gym.Application.Payments;

namespace Gym.Application.Attendances.SettleGuestVisit;

/// <summary>The same money checks as every other payment form (<see cref="PaymentRules"/>). A guest has no wallet.</summary>
public sealed class SettleGuestVisitValidator : AbstractValidator<SettleGuestVisitCommand>
{
    public SettleGuestVisitValidator()
    {
        RuleFor(command => command.Amount).ValidAmount();
        RuleFor(command => command.Method).ValidMoneyMethod();
        RuleFor(command => command.ReferenceNumber).ValidReferenceNumber();
    }
}
