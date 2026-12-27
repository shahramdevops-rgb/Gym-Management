using Gym.Application.Common;
using Gym.Domain.Announcements;
using Gym.Domain.Common;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Announcements.TakeBackAnnouncement;

/// <summary>«برداشتن»: an announcement leaves the members' app at once (BUSINESS_RULES.md §19).</summary>
/// <remarks>
/// Asked twice it changes nothing the second time, so no version is asked for: two presses at once want
/// the same thing.
/// </remarks>
public sealed class TakeBackAnnouncementHandler(IAppDbContext db, IGymCalendar calendar, TimeProvider time)
{
    public async Task<Result<AnnouncementResponse>> Handle(Guid id, CancellationToken cancellationToken)
    {
        var announcement = await db.Announcements.SingleOrDefaultAsync(row => row.Id == id, cancellationToken);
        if (announcement is null)
        {
            return Result.Failure<AnnouncementResponse>(AnnouncementErrors.NotFound);
        }

        announcement.TakeBack(time.GetUtcNow());
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Someone took it back at the same moment, which is all that ever changes in it. Their moment stands.
            db.ChangeTracker.Clear();
        }

        return (await AnnouncementReader.ReadAsync(
            db, db.Announcements.AsNoTracking().Where(row => row.Id == id), calendar.Today(), cancellationToken)).Single();
    }
}
