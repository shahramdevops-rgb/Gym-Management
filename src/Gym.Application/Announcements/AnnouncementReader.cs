using Gym.Application.Common;
using Gym.Domain.Announcements;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Announcements;

/// <summary>Reads announcements as the Owner sees them, for the list and after each change.</summary>
public static class AnnouncementReader
{
    public static async Task<List<AnnouncementResponse>> ReadAsync(
        IAppDbContext db, IQueryable<Announcement> announcements, DateOnly today, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(announcements);

        var rows = await announcements
            .Select(announcement => new
            {
                Announcement = announcement,
                MemberFullName = db.Members
                    .Where(member => member.Id == announcement.MemberId).Select(member => member.FullName).FirstOrDefault(),
                Code = db.DiscountCodes
                    .Where(code => code.Id == announcement.DiscountCodeId).Select(code => code.Code).FirstOrDefault(),
                SeenCount = db.SeenAnnouncements.Count(seen => seen.AnnouncementId == announcement.Id),
            })
            .ToListAsync(cancellationToken);

        return rows.ConvertAll(row => new AnnouncementResponse(
            row.Announcement.Id,
            row.Announcement.Title,
            row.Announcement.Text,
            row.Announcement.Audience,
            row.Announcement.EndedWithinDays,
            row.Announcement.MemberId,
            row.MemberFullName,
            row.Announcement.LastDay,
            row.Code,
            StateOf(row.Announcement, today),
            row.SeenCount,
            row.Announcement.CreatedAt));
    }

    private static AnnouncementState StateOf(Announcement announcement, DateOnly today)
    {
        if (announcement.TakenBackAt is not null)
        {
            return AnnouncementState.TakenBack;
        }

        return announcement.IsShownOn(today) ? AnnouncementState.Shown : AnnouncementState.Ended;
    }
}
