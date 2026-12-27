using Gym.Application.Coaching;
using Gym.Application.Common;
using Gym.Application.Payments;
using Gym.Application.Pricing;
using Gym.Application.Wallets;
using Gym.Domain.Common;
using Gym.Domain.Payments;
using Gym.Domain.Pricing;
using Gym.Domain.Subscriptions;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.OnlinePayments.GetPlanOffer;

/// <summary>
/// Whether the signed-in member can buy a plan in the app now, how they may pay for it, and what it would
/// be: the price of a session, the days, the first day, and the number of sessions the page starts from
/// (BUSINESS_RULES.md §17, §18). It promises nothing: buying checks everything again.
/// </summary>
public sealed class GetPlanOfferHandler(IAppDbContext db, IOnlinePaymentPolicy policy, IGymCalendar calendar)
{
    /// <summary>What the page starts from for a member who never had a plan.</summary>
    public const int SuggestedWithoutAPlan = 12;

    private static readonly IReadOnlyList<PlanDurationResponse> Durations =
        [.. Subscription.DurationTable.Select(row => new PlanDurationResponse(row.MaxSessions, row.Days))];

    public async Task<Result<PlanOfferResponse>> Handle(Guid siteAccountId, CancellationToken cancellationToken)
    {
        var member = await CoachingAccess.MemberAsync(db, siteAccountId, cancellationToken);
        if (member.IsFailure)
        {
            return Result.Failure<PlanOfferResponse>(member.Error);
        }

        var today = calendar.Today();
        var prices = await PriceLists.CurrentAsync(db, cancellationToken);
        var balance = await WalletLedger.GetBalanceAsync(db, member.Value.Id, cancellationToken);
        var refusal = await RefusalAsync(member.Value.Id, prices, balance, today, cancellationToken);

        var latestSessions = await db.Subscriptions.AsNoTracking()
            .Where(plan => plan.MemberId == member.Value.Id && plan.CancelledAt == null && !plan.IsSingleSession)
            .OrderByDescending(plan => plan.StartDate)
            .Select(plan => (int?)plan.TotalSessions)
            .FirstOrDefaultAsync(cancellationToken);

        return new PlanOfferResponse(
            refusal?.Code,
            policy.IsOpen,
            balance > 0 ? await WalletAsync(member.Value.Id, balance, prices, cancellationToken) : null,
            prices.SessionPrice,
            Subscription.MinSessionCount,
            Subscription.MaxSessionCount,
            Math.Clamp(latestSessions ?? SuggestedWithoutAPlan, Subscription.MinSessionCount, Subscription.MaxSessionCount),
            await PlanPurchaseRules.StartDateAsync(db, member.Value.Id, today, cancellationToken),
            Durations);
    }

    private async Task<PlanOfferWallet> WalletAsync(
        Guid memberId, decimal balance, PriceList prices, CancellationToken cancellationToken)
    {
        var settings = await WalletSettingsRow.CurrentAsync(db, cancellationToken);
        var debt = await AutomaticWallet.GetPayableDebtAsync(db, memberId, cancellationToken);

        return new PlanOfferWallet(
            balance,
            settings.IsEnabled,
            policy.IsOpen ? settings.OnlineRangeFor(balance - debt, prices.LargestPlanPrice) : null,
            debt);
    }

    /// <summary>
    /// The same questions as buying asks. With the gateway closed there is something to buy only for a
    /// member whose wallet holds the smallest plan; to anyone else buying is closed, as before there
    /// were wallets.
    /// </summary>
    private async Task<Error?> RefusalAsync(
        Guid memberId, PriceList prices, decimal balance, DateOnly today, CancellationToken cancellationToken)
    {
        var walletHoldsAPlan = Subscription.MinSessionCount * prices.SessionPrice is { } smallest && balance >= smallest;
        if (!policy.IsOpen && !walletHoldsAPlan)
        {
            return OnlinePaymentErrors.Closed;
        }

        var allowed = await PlanPurchaseRules.CheckAsync(db, memberId, today, paid: null, cancellationToken);
        if (allowed.IsFailure)
        {
            return allowed.Error;
        }

        return prices.SessionPrice is null ? PricingErrors.SessionPriceNotSet : null;
    }
}
