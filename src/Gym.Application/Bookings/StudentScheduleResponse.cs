using Gym.Application.Coaching;
using Gym.Application.Common;
using Gym.Application.Timetables;
using Gym.Domain.Bookings;
using Gym.Domain.Coaching;
using Gym.Domain.Timetables;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Bookings;

/// <summary>
/// One student's sessions on the trainer's side (BUSINESS_RULES.md §15 <i>Students in sessions</i>):
/// their «برنامهٔ ثابت» to edit, and every date they are in from today to the timetable's last day.
/// </summary>
/// <param name="Schedule">The latest schedule, the one in force or one from a later date; <c>null</c> when none reaches today.</param>
/// <param name="PeriodEndsOn">
/// The coaching period's last day (15.7h): a schedule ends on it or before. <c>null</c> for a link
/// made before 15.7h whose days left the trainer has not typed yet.
/// </param>
/// <param name="SelfPickPerWeek">
/// «برنامه‌چینی شاگرد» (15.6d): how many sessions a week the student may pick themselves;
/// <c>null</c> while the trainer has not allowed it.
/// </param>
/// <param name="ScheduleRequest">The student's pick waiting for the trainer to confirm or decline; <c>null</c> when none.</param>
public sealed record StudentScheduleResponse(
    DateOnly Today,
    DateOnly LastDay,
    Guid MemberId,
    string FullName,
    DateOnly? PeriodEndsOn,
    FixedScheduleResponse? Schedule,
    IReadOnlyList<PlaceResponse> Sessions,
    int? SelfPickPerWeek,
    ScheduleRequestResponse? ScheduleRequest)
{
    internal static async Task<StudentScheduleResponse> ForAsync(
        IAppDbContext db, TrainerLink link, DateOnly today, TimeOnly timeOfDay, CancellationToken cancellationToken)
    {
        var lastDay = TimetableRules.LastDay(today);
        var periodEndsOn = await CoachingPeriods.EndsOnAsync(db, link.Id, cancellationToken);
        var fullName = await db.Members.Where(member => member.Id == link.MemberId).Select(member => member.FullName).SingleAsync(cancellationToken);

        var latest = await db.FixedSchedules.AsNoTracking()
            .Include(schedule => schedule.Slots)
            .Where(schedule => schedule.LinkId == link.Id && schedule.EndsOn >= today)
            .OrderByDescending(schedule => schedule.StartsOn)
            .FirstOrDefaultAsync(cancellationToken);

        var timetable = await TrainerTimetable.DatesAsync(db, link.TrainerId, today, lastDay, cancellationToken);
        var places = await BookedPlaces.OfMemberAsync(db, link.MemberId, today, lastDay, cancellationToken);
        var sessions = places
            .Where(place => place.TrainerId == link.TrainerId)
            .Select(place => PlaceResponse.From(place, timetable, today, timeOfDay))
            .ToList();

        // Read again rather than from the link given: a caller may hold one read before its change.
        var selfPickPerWeek = await db.TrainerLinks.Where(row => row.Id == link.Id).Select(row => row.SelfPickPerWeek).SingleAsync(cancellationToken);
        var waiting = await db.ScheduleRequests.AsNoTracking()
            .Include(request => request.Slots)
            .SingleOrDefaultAsync(request => request.LinkId == link.Id && request.Status == ScheduleRequestStatus.Waiting, cancellationToken);

        return new StudentScheduleResponse(
            today,
            lastDay,
            link.MemberId,
            fullName,
            periodEndsOn,
            latest is null ? null : FixedScheduleResponse.From(latest),
            sessions,
            selfPickPerWeek,
            waiting is null ? null : ScheduleRequestResponse.From(waiting));
    }
}
