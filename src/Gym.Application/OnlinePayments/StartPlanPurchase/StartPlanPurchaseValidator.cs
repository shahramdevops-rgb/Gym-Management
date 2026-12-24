using FluentValidation;

using Gym.Domain.Subscriptions;

namespace Gym.Application.OnlinePayments.StartPlanPurchase;

/// <summary>The same limits as at the desk (BUSINESS_RULES.md §3), so the page hears about the field.</summary>
public sealed class StartPlanPurchaseValidator : AbstractValidator<StartPlanPurchaseCommand>
{
    public StartPlanPurchaseValidator()
    {
        RuleFor(command => command.SessionCount)
            .GreaterThanOrEqualTo(Subscription.MinSessionCount)
            .WithErrorCode(SubscriptionErrors.SessionCountTooLow.Code)
            .WithMessage(SubscriptionErrors.SessionCountTooLow.Description);

        RuleFor(command => command.SessionCount)
            .LessThanOrEqualTo(Subscription.MaxSessionCount)
            .WithErrorCode(SubscriptionErrors.SessionCountTooHigh.Code)
            .WithMessage(SubscriptionErrors.SessionCountTooHigh.Description);
    }
}
