using Gym.Application.Common;
using Gym.Domain.Attendances;
using Gym.Domain.Common;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Attendances.LastEntry;

/// <summary>Reading the one last-entry row, in one place, for the settings screen and every check-in.</summary>
/// <remarks>
/// The row always exists: the migration seeds it and nothing deletes it. A missing row is a broken
/// database, not a business answer, so <c>SingleAsync</c> throws rather than returning an error.
/// </remarks>
public static class LastEntrySchedules
{
    /// <summary>Tracked, for the edit.</summary>
    public static Task<LastEntrySchedule> ForUpdateAsync(IAppDbContext db, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);

        return db.LastEntrySchedules.SingleAsync(schedule => schedule.Id == LastEntrySchedule.TheId, cancellationToken);
    }

    /// <summary>Not tracked, for reading.</summary>
    public static Task<LastEntrySchedule> CurrentAsync(IAppDbContext db, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);

        return db.LastEntrySchedules.AsNoTracking()
            .SingleAsync(schedule => schedule.Id == LastEntrySchedule.TheId, cancellationToken);
    }

    /// <summary>
    /// Whether a visit may begin now, on the gym's clock (BUSINESS_RULES.md §7 <i>Last entry</i>).
    /// Every way in asks this first, before it reads, locks or sells anything: a member, a
    /// cardio-only visit and a guest alike, on a locker or a reserve place.
    /// </summary>
    public static async Task<Result> EnsureEntryOpenAsync(
        IAppDbContext db, IGymCalendar calendar, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(calendar);

        var schedule = await CurrentAsync(db, cancellationToken);
        var now = calendar.Now();

        return schedule.EnsureEntryOpen(now.DayOfWeek, TimeOnly.FromDateTime(now));
    }
}
