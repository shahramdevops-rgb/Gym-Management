using Gym.Application.Bookings;
using Gym.Application.Common;
using Gym.Application.Timetables;
using Gym.Domain.Bookings;
using Gym.Domain.Coaching;
using Gym.Domain.Common;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Coaching;

/// <summary>
/// A trainer's top students of a Jalali month worked out from the attendance (BUSINESS_RULES.md §15
/// <i>The month's top students</i>, task 15.7t): each student's sessions with this trainer marked as
/// their «حضور» marks them, counted and ranked by <see cref="TopStudents"/>. Shared by the nightly run
/// that tells a month just over and by the trainer's «برترهای ماه» for a month not told.
/// </summary>
internal static class TopStudentsReading
{
    /// <summary>
    /// The month's top three, up to today for the month now. Only the students who are the trainer's
    /// at the month's end (today for the month now): a link started by then and not ended by then.
    /// </summary>
    public static async Task<IReadOnlyList<RankedStudent>> RankAsync(
        IAppDbContext db, IGymCalendar calendar, Guid trainerId, JalaliMonth month, CancellationToken cancellationToken)
    {
        var today = calendar.Today();
        var now = calendar.TimeOfDay();
        var from = month.FirstDay;
        var last = month.LastDay < today ? month.LastDay : today;
        if (last < from)
        {
            return [];
        }

        // A member the desk deactivated is left out, so the next ones move up: they would get no card
        // and no SMS, and their place would be told to nobody (decided by the developer, 1405/09/26).
        var students = (await StudentsAt(db, last)
            .Where(link => link.TrainerId == trainerId)
            .Where(link => db.Members.Any(member => member.Id == link.MemberId && member.IsActive))
            .Select(link => link.MemberId)
            .ToListAsync(cancellationToken))
            .ToHashSet();
        if (students.Count == 0)
        {
            return [];
        }

        // Every place of the trainer's first, since a leave read back by a single booking is decided by it.
        var allPlaces = await BookedPlaces.OfTrainerAsync(db, trainerId, from, last, cancellationToken);
        var leaves = PresenceReading.NotBackIn(
                await PresenceReading.LeavesOfTrainerAsync(db, trainerId, from, last, cancellationToken), allPlaces)
            .Where(leave => students.Contains(leave.MemberId))
            .ToList();
        var places = allPlaces.Where(place => students.Contains(place.MemberId)).ToList();

        var timetable = await TrainerTimetable.DatesAsync(db, trainerId, from, last, cancellationToken);
        var visits = await PresenceReading.VisitsAsync(db, calendar, students, from, last, cancellationToken);

        bool StillThere(DateOnly date, TimeOnly start, TimeOnly end) =>
            timetable.SessionsOn(date).Any(session => session.Start == start && session.End == end);

        IEnumerable<DayVisit> VisitsOn(Guid memberId, DateOnly date) => visits.GetValueOrDefault((memberId, date)) ?? [];

        // The same marks as the student's «حضور» (AttendanceReading): a session gone from the
        // timetable is «لغو شد», a date left is «مرخصی» unless they came anyway.
        var states = places
            .Select(place => (place.MemberId, State: StillThere(place.Date, place.Start, place.End)
                ? PresenceRules.Mark(place.Date, place.Start, place.End, VisitsOn(place.MemberId, place.Date), today, now).State
                : SessionPresence.Cancelled))
            .Concat(leaves.Select(leave => (leave.MemberId, State: StillThere(leave.Date, leave.Start, leave.End)
                ? PresenceRules.MarkOnLeave(leave.Date, leave.Start, leave.End, VisitsOn(leave.MemberId, leave.Date), today, now).State
                : SessionPresence.Leave)))
            .ToLookup(row => row.MemberId, row => row.State);

        return TopStudents.Rank(students.Select(memberId => TopStudents.Count(memberId, states[memberId])));
    }

    /// <summary>The links of every trainer's students at the end of <paramref name="last"/>: started by then, not ended by then.</summary>
    public static IQueryable<TrainerLink> StudentsAt(IAppDbContext db, DateOnly last) =>
        db.TrainerLinks.AsNoTracking()
            .Where(link => link.StartedOn <= last && (link.EndedOn == null || link.EndedOn > last));
}
