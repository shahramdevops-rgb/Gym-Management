using Gym.Application.Common;
using Gym.Domain.Common;

namespace Gym.Application.Coaching.GetMyTopPlaces;

/// <summary>«شاگرد برتر ماه» on the member's home (BUSINESS_RULES.md §15 <i>The month's top students</i>, task 15.7t).</summary>
public sealed class GetMyTopPlacesHandler(IAppDbContext db, IGymCalendar calendar)
{
    public async Task<Result<MyTopPlacesResponse>> Handle(Guid siteAccountId, CancellationToken cancellationToken)
    {
        var member = await CoachingAccess.MemberAsync(db, siteAccountId, cancellationToken);
        if (member.IsFailure)
        {
            return Result.Failure<MyTopPlacesResponse>(member.Error);
        }

        return await MyTopPlacesResponse.ForMemberAsync(db, member.Value.Id, calendar.Today(), cancellationToken);
    }
}
