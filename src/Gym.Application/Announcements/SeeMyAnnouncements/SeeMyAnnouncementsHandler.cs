using Gym.Application.Coaching;
using Gym.Application.Common;
using Gym.Domain.Announcements;
using Gym.Domain.Common;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Announcements.SeeMyAnnouncements;

/// <summary>
/// The member pressed «دیدم» (BUSINESS_RULES.md §19). Sent twice, nothing changes.
/// </summary>
/// <remarks>
/// Under the member's lock: two presses at once come one after the other, and the second
/// finds them seen instead of running into the unique index.
/// </remarks>
public sealed class SeeMyAnnouncementsHandler(IAppDbContext db, IGymCalendar calendar, TimeProvider time)
{
    public async Task<Result<MyAnnouncementsResponse>> Handle(
        Guid siteAccountId, SeeMyAnnouncementsCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var member = await CoachingAccess.MemberAsync(db, siteAccountId, cancellationToken);
        if (member.IsFailure)
        {
            return Result.Failure<MyAnnouncementsResponse>(member.Error);
        }

        var memberId = member.Value.Id;
        var asked = (command.Ids ?? []).ToHashSet();

        await using (var transaction = await db.BeginTransactionAsync(cancellationToken))
        {
            await db.LockMemberAsync(memberId, cancellationToken);

            var shown = await ShownAnnouncements.ToMemberAsync(db, memberId, calendar.Today(), cancellationToken);
            var ids = shown.Select(announcement => announcement.Id).Where(asked.Contains).ToList();
            var alreadySeen = await db.SeenAnnouncements
                .Where(row => row.MemberId == memberId && ids.Contains(row.AnnouncementId))
                .Select(row => row.AnnouncementId)
                .ToListAsync(cancellationToken);

            foreach (var id in ids.Except(alreadySeen))
            {
                db.SeenAnnouncements.Add(new SeenAnnouncement(id, memberId));
            }

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return await MyAnnouncementsResponse.ForMemberAsync(db, memberId, calendar, time.GetUtcNow(), cancellationToken);
    }
}
