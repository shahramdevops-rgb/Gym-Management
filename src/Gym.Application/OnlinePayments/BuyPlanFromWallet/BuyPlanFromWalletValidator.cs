using FluentValidation;

using Gym.Domain.Subscriptions;

namespace Gym.Application.OnlinePayments.BuyPlanFromWallet;

/// <summary>
/// The same limits as at the desk (BUSINESS_RULES.md §3). The amount and the first day are not checked
/// here: they are compared with the plan's own, under the member's lock.
/// </summary>
public sealed class BuyPlanFromWalletValidator : AbstractValidator<BuyPlanFromWalletCommand>
{
    public BuyPlanFromWalletValidator()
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
