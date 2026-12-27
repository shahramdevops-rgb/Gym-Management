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
/// an active member of the gym, not a site user, with room for one more plan waiting to start and no
/// earlier payment still being verified. Asked as a purchase starts, and once more before its money is
/// verified, since any of these may have changed while the member was at the bank.
/// </summary>
internal static class PlanPurchaseRules
{
    /// <param name="paid">
    /// The purchase whose money is being decided, which does not stand in its own way; <c>null</c> before
    /// there is one.
    /// </param>
    public static async Task<Result> CheckAsync(
        IAppDbContext db, Guid memberId, DateOnly today, OnlinePayment? paid, CancellationToken cancellationToken)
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
        if (plans.Count(plan => plan.GetStatus(today) == SubscriptionStatus.Upcoming) >= OnlinePayment.MaxWaitingPlans)
        {
            return Result.Failure(OnlinePaymentErrors.TooManyPlansWaiting);
        }

        // Several plans may wait, so this is what tells the next plan bought on purpose from the same one
        // paid twice: a plan written since the member left for the bank is one they did not know of.
        if (paid is not null && await db.Subscriptions.AnyAsync(
            plan => plan.MemberId == memberId && plan.CancelledAt == null && !plan.IsSingleSession && plan.CreatedAt > paid.StartedAt,
            cancellationToken))
        {
            return Result.Failure(OnlinePaymentErrors.PlanRecordedMeanwhile);
        }

        // Accepted and not verified yet: its plan may be written any minute, and this one's beside it.
        // A wallet's charge or a debt in the same state brings no plan, so it stands in nobody's way.
        var paidId = paid?.Id;
        var earlierUnsettled = await db.OnlinePayments.AnyAsync(
            row => row.MemberId == memberId
                && row.Id != paidId
                && row.Purpose == OnlinePaymentPurpose.Plan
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
