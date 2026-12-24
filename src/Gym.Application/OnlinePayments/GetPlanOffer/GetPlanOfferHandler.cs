using Gym.Application.Coaching;
using Gym.Application.Common;
using Gym.Application.Pricing;
using Gym.Domain.Common;
using Gym.Domain.Payments;
using Gym.Domain.Pricing;
using Gym.Domain.Subscriptions;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.OnlinePayments.GetPlanOffer;

/// <summary>
/// Whether the signed-in member can buy a plan online now, and what it would be: the price of a
/// session, the days, the first day, and the number of sessions «تمدید» starts from (BUSINESS_RULES.md
/// §17). It promises nothing: starting the purchase checks everything again and fixes the price.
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
        var refusal = await RefusalAsync(member.Value.Id, prices, today, cancellationToken);

        // Not tracked: working out the start date may close a used-up plan early, which only a sale does.
        var plans = await db.Subscriptions.AsNoTracking()
            .Where(plan => plan.MemberId == member.Value.Id && plan.CancelledAt == null && !plan.IsSingleSession)
            .ToListAsync(cancellationToken);
        var latest = plans.MaxBy(plan => plan.StartDate);

        return new PlanOfferResponse(
            refusal?.Code,
            prices.SessionPrice,
            Subscription.MinSessionCount,
            Subscription.MaxSessionCount,
            Math.Clamp(latest?.TotalSessions ?? SuggestedWithoutAPlan, Subscription.MinSessionCount, Subscription.MaxSessionCount),
            SubscriptionSchedule.NextStartDate(today, plans.Where(plan => plan.EndDate >= today)),
            Durations);
    }

    /// <summary>The same questions, in the same order, as starting a purchase.</summary>
    private async Task<Error?> RefusalAsync(Guid memberId, PriceList prices, DateOnly today, CancellationToken cancellationToken)
    {
        if (!policy.IsOpen)
        {
            return OnlinePaymentErrors.Closed;
        }

        var allowed = await PlanPurchaseRules.CheckAsync(db, memberId, today, purchaseId: null, cancellationToken);
        if (allowed.IsFailure)
        {
            return allowed.Error;
        }

        return prices.SessionPrice is null ? PricingErrors.SessionPriceNotSet : null;
    }
}
