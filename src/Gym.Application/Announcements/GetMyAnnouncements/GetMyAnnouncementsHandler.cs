using Gym.Application.Coaching;
using Gym.Application.Common;
using Gym.Domain.Common;

namespace Gym.Application.Announcements.GetMyAnnouncements;

/// <summary>What the gym tells the signed-in member today, for the bell and the page «اعلان‌ها» (BUSINESS_RULES.md §19).</summary>
public sealed class GetMyAnnouncementsHandler(IAppDbContext db, IGymCalendar calendar, TimeProvider time)
{
    public async Task<Result<MyAnnouncementsResponse>> Handle(Guid siteAccountId, CancellationToken cancellationToken)
    {
        var member = await CoachingAccess.MemberAsync(db, siteAccountId, cancellationToken);

        return member.IsFailure
            ? Result.Failure<MyAnnouncementsResponse>(member.Error)
            : await MyAnnouncementsResponse.ForMemberAsync(db, member.Value.Id, calendar, time.GetUtcNow(), cancellationToken);
    }
}
