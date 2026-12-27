using Gym.Domain.Subscriptions;

namespace Gym.Application.OnlinePayments.BuyPlanFromWallet;

/// <summary>The plan just bought, for the page to show at once: there is no bank to wait for.</summary>
/// <param name="Amount">What came off the wallet.</param>
/// <param name="DiscountAmount">What a discount code took off the price before that; 0 without one (§3).</param>
/// <param name="StartDate">The plan's first day: today, or after the plan the member has.</param>
/// <param name="EndDate">Its last day, that day included.</param>
/// <param name="BalanceAfter">What is on the wallet now.</param>
public sealed record BoughtFromWalletResponse(
    Guid SubscriptionId,
    int SessionCount,
    int DurationDays,
    decimal Amount,
    decimal DiscountAmount,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal BalanceAfter)
{
    public static BoughtFromWalletResponse From(Subscription plan, decimal balanceAfter)
    {
        ArgumentNullException.ThrowIfNull(plan);

        return new BoughtFromWalletResponse(
            plan.Id, plan.TotalSessions, plan.DurationDays, plan.Price, plan.DiscountAmount, plan.StartDate, plan.EndDate,
            balanceAfter);
    }
}
