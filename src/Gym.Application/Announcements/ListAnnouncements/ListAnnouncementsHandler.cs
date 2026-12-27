using Gym.Application.Common;
using Gym.Application.Common.Paging;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Announcements.ListAnnouncements;

/// <summary>Every announcement, the newest first (BUSINESS_RULES.md §19). Owner only.</summary>
public sealed class ListAnnouncementsHandler(IAppDbContext db, IGymCalendar calendar)
{
    public async Task<PagedResponse<AnnouncementResponse>> Handle(ListAnnouncementsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var announcements = db.Announcements.AsNoTracking();
        var totalCount = await announcements.CountAsync(cancellationToken);

        // Id breaks ties so paging never repeats or skips a row.
        var page = announcements
            .OrderByDescending(announcement => announcement.CreatedAt)
            .ThenByDescending(announcement => announcement.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize);

        return new PagedResponse<AnnouncementResponse>(
            await AnnouncementReader.ReadAsync(db, page, calendar.Today(), cancellationToken), query.Page, query.PageSize, totalCount);
    }
}
