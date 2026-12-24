using Gym.Application.Common;
using Gym.Domain.Common;
using Gym.Domain.Members;
using Gym.Domain.Payments;
using Gym.Domain.Subscriptions;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.OnlinePayments;

/// <summary>
/// Whether a member may buy a plan online today (BUSINESS_RULES.md §17 <i>What is sold, to whom</i>):
/// an active member with no plan waiting to start. Asked as a purchase starts, and once more before
/// its money is verified, since the desk may have changed either while the member was at the bank.
/// </summary>
internal static class PlanPurchaseRules
{
    public static async Task<Result> CheckAsync(
        IAppDbContext db, Guid memberId, DateOnly today, CancellationToken cancellationToken)
    {
        var member = await db.Members.AsNoTracking().SingleAsync(row => row.Id == memberId, cancellationToken);
        var canReceive = member.EnsureCanReceiveSubscription();
        if (canReceive.IsFailure)
        {
            return canReceive;
        }

        var plans = await db.Subscriptions.AsNoTracking()
            .Where(plan => plan.MemberId == memberId && plan.CancelledAt == null && !plan.IsSingleSession && plan.StartDate > today)
            .ToListAsync(cancellationToken);

        return plans.Exists(plan => plan.GetStatus(today) == SubscriptionStatus.Upcoming)
            ? Result.Failure(OnlinePaymentErrors.PlanAlreadyWaiting)
            : Result.Success();
    }
}
