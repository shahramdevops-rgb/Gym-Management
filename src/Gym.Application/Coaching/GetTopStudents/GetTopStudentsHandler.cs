using Gym.Application.Common;
using Gym.Domain.Coaching;
using Gym.Domain.Common;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Coaching.GetTopStudents;

/// <summary>
/// The trainer's «برترهای ماه» (BUSINESS_RULES.md §15 <i>The month's top students</i>, task 15.7t): any
/// Jalali month up to this one. A month the nightly run told reads the rows it kept, so the trainer
/// sees what the students were told; any other month (this one, «تا امروز», or one from before the
/// run) is worked out from the attendance as it is now.
/// </summary>
public sealed class GetTopStudentsHandler(IAppDbContext db, IGymCalendar calendar)
{
    public async Task<Result<TopStudentsResponse>> Handle(Guid siteAccountId, int year, int month, CancellationToken cancellationToken)
    {
        var trainer = await CoachingAccess.TrainerAsync(db, siteAccountId, cancellationToken);
        if (trainer.IsFailure)
        {
            return Result.Failure<TopStudentsResponse>(trainer.Error);
        }

        var thisMonth = JalaliMonth.Of(calendar.Today());
        if (!JalaliMonth.IsValid(year, month) || new JalaliMonth(year, month) > thisMonth)
        {
            return Result.Failure<TopStudentsResponse>(CoachingErrors.TopStudentsMonthInvalid);
        }

        var asked = new JalaliMonth(year, month);
        var trainerId = trainer.Value.Id;
        var announced = await db.TopStudentsRuns.AnyAsync(run => run.Year == year && run.Month == month, cancellationToken);

        var ranked = announced
            ? await db.MonthlyTopStudents.AsNoTracking()
                .Where(row => row.TrainerId == trainerId && row.Year == year && row.Month == month)
                .Select(row => new RankedStudent(row.MemberId, row.Place, row.Sessions, row.OnTime, row.Absent))
                .ToListAsync(cancellationToken)
            : await TopStudentsReading.RankAsync(db, calendar, trainerId, asked, cancellationToken);

        var memberIds = ranked.Select(student => student.MemberId).ToList();
        var names = await db.Members.AsNoTracking()
            .Where(member => memberIds.Contains(member.Id))
            .ToDictionaryAsync(member => member.Id, member => member.FullName, cancellationToken);
        var studentsNow = (await db.TrainerLinks.AsNoTracking()
                .Where(link => link.TrainerId == trainerId && link.EndedOn == null && memberIds.Contains(link.MemberId))
                .Select(link => link.MemberId)
                .ToListAsync(cancellationToken))
            .ToHashSet();

        var students = ranked
            .Select(student => new TopStudentResponse(
                student.MemberId,
                names[student.MemberId],
                student.Place,
                student.Sessions,
                student.OnTime,
                student.Percent,
                studentsNow.Contains(student.MemberId)))
            .OrderBy(student => student.Place)
            .ThenBy(student => student.FullName, StringComparer.Ordinal)
            .ToList();

        return new TopStudentsResponse(year, month, IsOver: asked < thisMonth, announced, students);
    }
}
