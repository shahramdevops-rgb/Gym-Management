using Gym.Application.Common;
using Gym.Application.Notifications.SendTopStudentSms;
using Gym.Domain.Coaching;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Coaching.AnnounceTopStudents;

/// <summary>
/// The nightly run that tells each trainer's top students of the Jalali month just over
/// (BUSINESS_RULES.md §15 <i>The month's top students</i>, task 15.7t): it keeps every trainer's top
/// three as <see cref="MonthlyTopStudent"/> rows, which the member's home shows as a card until
/// «دیدم», and marks the month told with a <see cref="TopStudentsRun"/>.
/// </summary>
/// <remarks>
/// <para>
/// No HTTP endpoint calls this; Gym.Infrastructure/Jobs schedules it every night with Hangfire. It
/// does something only in the first <see cref="TopStudents.AnnounceWithinDays"/> days of a month,
/// and only once a month: a night it missed (the server down) is made up the next, and a month
/// whose first days passed before the release is never told.
/// </para>
/// <para>
/// The whole month in one transaction under the coaching lock, so two runs at once tell it once:
/// the second finds the first's run row (a unique index holds it too). The rows go through the same
/// <c>SaveChangesAsync</c> as every other write, so the audit log has them, by «سیستم».
/// </para>
/// <para>
/// Each first place then gets an SMS, through <see cref="TopStudentSms"/> after the commit, when it
/// is on: at 10:00 that morning, since the run is at night.
/// </para>
/// </remarks>
public sealed class AnnounceTopStudentsHandler(IAppDbContext db, IGymCalendar calendar, TopStudentSms topStudentSms)
{
    /// <returns>How many students were told; 0 when there was nothing to do.</returns>
    public async Task<int> Handle(CancellationToken cancellationToken)
    {
        var today = calendar.Today();
        if (TopStudents.MonthToAnnounce(today) is not { } month)
        {
            return 0;
        }

        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        await db.LockCoachingAsync(cancellationToken);

        if (await db.TopStudentsRuns.AnyAsync(run => run.Year == month.Year && run.Month == month.Month, cancellationToken))
        {
            return 0;
        }

        var trainerIds = await TopStudentsReading.StudentsAt(db, month.LastDay)
            .Select(link => link.TrainerId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var places = new List<MonthlyTopStudent>();
        foreach (var trainerId in trainerIds)
        {
            foreach (var student in await TopStudentsReading.RankAsync(db, calendar, trainerId, month, cancellationToken))
            {
                places.Add(MonthlyTopStudent.Create(trainerId, month, student, today));
            }
        }

        db.MonthlyTopStudents.AddRange(places);
        db.TopStudentsRuns.Add(TopStudentsRun.Of(month));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var firsts = places.Where(place => place.Place == 1).Select(place => place.Id).ToList();
        await topStudentSms.QueueAsync(firsts, CancellationToken.None);

        return places.Count;
    }
}
