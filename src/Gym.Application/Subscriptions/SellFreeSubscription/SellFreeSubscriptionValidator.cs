using FluentValidation;

using Gym.Domain.Subscriptions;

namespace Gym.Application.Subscriptions.SellFreeSubscription;

/// <summary>
/// The same limits <see cref="Subscription.CreateFreeMembership"/> enforces, checked first so the
/// form hears about each field before anything touches the database.
/// </summary>
public sealed class SellFreeSubscriptionValidator : AbstractValidator<SellFreeSubscriptionCommand>
{
    public SellFreeSubscriptionValidator()
    {
        RuleFor(command => command.SessionCount)
            .GreaterThanOrEqualTo(Subscription.MinSessionCount)
            .WithErrorCode(SubscriptionErrors.SessionCountTooLow.Code)
            .WithMessage(SubscriptionErrors.SessionCountTooLow.Description);

        RuleFor(command => command.SessionCount)
            .LessThanOrEqualTo(Subscription.MaxSessionCount)
            .WithErrorCode(SubscriptionErrors.SessionCountTooHigh.Code)
            .WithMessage(SubscriptionErrors.SessionCountTooHigh.Description);

        // NotEmpty refuses whitespace too, as the entity does after trimming.
        RuleFor(command => command.Reason)
            .NotEmpty()
            .WithErrorCode(SubscriptionErrors.FreeReasonRequired.Code)
            .WithMessage(SubscriptionErrors.FreeReasonRequired.Description)
            .MaximumLength(Subscription.FreeReasonMaxLength)
            .WithErrorCode(SubscriptionErrors.FreeReasonTooLong.Code)
            .WithMessage(SubscriptionErrors.FreeReasonTooLong.Description);
    }
}
