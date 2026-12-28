using Gym.Application.Common;
using Gym.Domain.Common;
using Gym.Domain.Notifications;

namespace Gym.Application.Notifications.Broadcasts.GetBroadcastAudience;

/// <summary>
/// <c>GET /api/sms/broadcasts/audience</c>: the size of one group and its longest first name, read as the
/// Owner chooses it (tasks 10.13 and 17.10). Owner only.
/// </summary>
public sealed class GetBroadcastAudienceHandler(BroadcastRecipients recipients, IGymCalendar calendar)
{
    public async Task<Result<BroadcastGroupResponse>> Handle(GetBroadcastAudienceQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.Audience is not { } audience)
        {
            return Result.Failure<BroadcastGroupResponse>(SmsBroadcastErrors.UnknownAudience);
        }

        var group = BroadcastGroup.Create(audience, query.EndedWithinDays, query.MemberId);
        if (group.IsFailure)
        {
            return Result.Failure<BroadcastGroupResponse>(group.Error);
        }

        var found = await recipients.FindAsync(
            group.Value, query.DiscountCodeId, calendar.Today(), withoutMessageOf: null, cancellationToken);

        return new BroadcastGroupResponse(found.Count, BroadcastRecipients.LongestFirstName(found));
    }
}
