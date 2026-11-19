using Gym.Application.Common;
using Gym.Domain.Common;
using Gym.Domain.Members;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Subscriptions.SellFreeSubscription;

/// <summary>
/// Gives a member a free plan (BUSINESS_RULES.md §4 <i>Free plan</i>, task 6.5.39): so many sessions
/// for the days they give, at price 0, with the Owner's reason, starting today or queued after the
/// member's latest plan like any sale. Owner only; the endpoint's policy says so.
/// </summary>
public sealed class SellFreeSubscriptionHandler(IAppDbContext db, SubscriptionSeller seller)
{
    public async Task<Result<SubscriptionResponse>> Handle(
        Guid memberId, SellFreeSubscriptionCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var member = await db.Members.AsNoTracking().SingleOrDefaultAsync(m => m.Id == memberId, cancellationToken);
        if (member is null)
        {
            return Result.Failure<SubscriptionResponse>(MemberErrors.NotFound);
        }

        return await seller.SellFreeMembershipAsync(member, command.SessionCount, command.Reason, cancellationToken);
    }
}
