using Gym.Application.Common;
using Gym.Domain.Common;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Coaching.SeeMyTopPlaces;

/// <summary>
/// The member presses «دیدم» on «شاگرد برتر ماه» (task 15.7t): the months the card showed leave the
/// home. An id that is not the member's, or already seen, is passed over, so pressed twice nothing
/// changes.
/// </summary>
/// <remarks>
/// No lock: only the member writes these rows' «دیدم», and two presses at once both set a moment
/// that the entity keeps once (<see cref="Domain.Coaching.MonthlyTopStudent.MarkSeen"/>).
/// </remarks>
public sealed class SeeMyTopPlacesHandler(IAppDbContext db, IGymCalendar calendar, TimeProvider time)
{
    public async Task<Result<MyTopPlacesResponse>> Handle(Guid siteAccountId, SeeCoachingNewsCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var member = await CoachingAccess.MemberAsync(db, siteAccountId, cancellationToken);
        if (member.IsFailure)
        {
            return Result.Failure<MyTopPlacesResponse>(member.Error);
        }

        var memberId = member.Value.Id;
        var ids = command.DistinctIds();
        var now = time.GetUtcNow();

        var rows = await db.MonthlyTopStudents
            .Where(row => ids.Contains(row.Id) && row.MemberId == memberId && row.SeenAt == null)
            .ToListAsync(cancellationToken);
        foreach (var row in rows)
        {
            row.MarkSeen(now);
        }

        await db.SaveChangesAsync(cancellationToken);

        return await MyTopPlacesResponse.ForMemberAsync(db, memberId, calendar.Today(), cancellationToken);
    }
}
