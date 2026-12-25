using Gym.Application.Common;
using Gym.Application.Members;
using Gym.Domain.Common;
using Gym.Domain.Members;
using Gym.Domain.Payments;
using Gym.Domain.Subscriptions;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.OnlinePayments;

/// <summary>
/// Whether a member may buy a plan online today (BUSINESS_RULES.md §17 <i>What is sold, to whom</i>):
/// an active member of the gym, not a site user, with no plan waiting to start and no earlier payment
/// still being verified. Asked as a purchase starts, and once more before its money is verified, since
/// any of these may have changed while the member was at the bank.
/// </summary>
internal static class PlanPurchaseRules
{
    /// <param name="purchaseId">
    /// The purchase being decided, which does not stand in its own way; <c>null</c> before there is one.
    /// </param>
    public static async Task<Result> CheckAsync(
        IAppDbContext db, Guid memberId, DateOnly today, Guid? purchaseId, CancellationToken cancellationToken)
    {
        var member = await db.Members.AsNoTracking().SingleAsync(row => row.Id == memberId, cancellationToken);
        var canReceive = member.EnsureCanReceiveSubscription();
        if (canReceive.IsFailure)
        {
            return canReceive;
        }

        if (await db.Members.Where(SiteUserRule.IsSiteUser(db)).AnyAsync(row => row.Id == memberId, cancellationToken))
        {
            return Result.Failure(OnlinePaymentErrors.MembersOnly);
        }

        var plans = await db.Subscriptions.AsNoTracking()
            .Where(plan => plan.MemberId == memberId && plan.CancelledAt == null && !plan.IsSingleSession && plan.StartDate > today)
            .ToListAsync(cancellationToken);
        if (plans.Exists(plan => plan.GetStatus(today) == SubscriptionStatus.Upcoming))
        {
            return Result.Failure(OnlinePaymentErrors.PlanAlreadyWaiting);
        }

        // Accepted and not verified yet: its plan may be written any minute, and this one's beside it.
        // A wallet's charge in the same state brings no plan, so it stands in nobody's way.
        var earlierUnsettled = await db.OnlinePayments.AnyAsync(
            row => row.MemberId == memberId
                && row.Id != purchaseId
                && row.SessionCount != null
                && row.Status == OnlinePaymentStatus.Open
                && row.AcceptedAt != null,
            cancellationToken);

        return earlierUnsettled
            ? Result.Failure(OnlinePaymentErrors.EarlierPaymentUnsettled)
            : Result.Success();
    }

    /// <summary>The first day of a plan bought today, as at the desk (§4): today, or after the plan they have.</summary>
    /// <remarks>Not tracked: working it out may close a used-up plan early, which only a sale does.</remarks>
    public static async Task<DateOnly> StartDateAsync(
        IAppDbContext db, Guid memberId, DateOnly today, CancellationToken cancellationToken)
    {
        var plans = await db.Subscriptions.AsNoTracking()
            .Where(plan => plan.MemberId == memberId && plan.CancelledAt == null && !plan.IsSingleSession && plan.EndDate >= today)
            .ToListAsync(cancellationToken);

        return SubscriptionSchedule.NextStartDate(today, plans);
    }
}
