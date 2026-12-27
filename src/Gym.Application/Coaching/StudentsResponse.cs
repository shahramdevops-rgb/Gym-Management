using Gym.Application.Bookings;
using Gym.Application.Common;
using Gym.Domain.Bookings;
using Gym.Domain.Coaching;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Coaching;

/// <summary>
/// The trainer's side of the site (BUSINESS_RULES.md §15 <i>A member and their trainer</i>): the
/// requests waiting for their answer, and «شاگردان من». The trainer sees each member's name and
/// phone (decided by the developer, 1405/08/07, 15.4).
/// </summary>
/// <remarks>
/// A request from a member the desk has deactivated is left out until the member is active again:
/// it cannot be accepted meanwhile. A student the desk deactivated stays, marked
/// <see cref="StudentResponse.IsActive"/> false, since the link outlives it.
/// </remarks>
/// <param name="PeriodSoonDays">
/// From this many days left «شاگردان من» marks a student, the last day counting as one: the SMS
/// settings' number for the coaching period's last days (§15 <i>The coaching period</i>, task 15.7n),
/// whether that SMS is on or off, so the trainer sees it the day the student gets the SMS.
/// </param>
/// <param name="RenewalRequests">
/// The students' «درخواست تمدید» waiting for the trainer (15.7o), shown in «درخواست‌ها» beside the
/// requests to be a trainer; a deactivated member's is left out, as theirs are.
/// </param>
/// <param name="ScheduleRequests">
/// The programs students picked themselves, waiting for the trainer (15.6d), in «درخواست‌ها» too; a
/// deactivated member's is left out, as theirs are.
/// </param>
public sealed record StudentsResponse(
    IReadOnlyList<StudentRequestResponse> Requests,
    IReadOnlyList<RenewalRequestResponse> RenewalRequests,
    IReadOnlyList<StudentResponse> Students,
    int PeriodSoonDays,
    IReadOnlyList<ScheduleRequestItemResponse> ScheduleRequests)
{
    public static async Task<StudentsResponse> ForAsync(IAppDbContext db, Guid trainerId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);

        // Ordered before the records are made: EF Core cannot order by a constructor's argument.
        var requests = await db.TrainerRequests.AsNoTracking()
            .Where(request => request.TrainerId == trainerId && request.Status == TrainerRequestStatus.Pending)
            .Join(db.Members.Where(member => member.IsActive), request => request.MemberId, member => member.Id,
                (request, member) => new { Request = request, Member = member })
            .OrderBy(pair => pair.Request.CreatedAt)
            .Select(pair => new StudentRequestResponse(
                pair.Request.Id, pair.Member.Id, pair.Member.FullName, pair.Member.PhoneNumber, pair.Request.RequestedOn))
            .ToListAsync(cancellationToken);

        var renewals = await db.RenewalRequests.AsNoTracking()
            .Where(request => request.Status == RenewalRequestStatus.Pending)
            .Join(db.TrainerLinks.Where(link => link.TrainerId == trainerId && link.EndedOn == null),
                request => request.LinkId, link => link.Id, (request, link) => new { Request = request, Link = link })
            .Join(db.Members.Where(member => member.IsActive), pair => pair.Link.MemberId, member => member.Id,
                (pair, member) => new { pair.Request, pair.Link, Member = member })
            .OrderBy(row => row.Request.CreatedAt)
            .Select(row => new RenewalRequestResponse(
                row.Request.Id,
                row.Member.Id,
                row.Member.FullName,
                row.Member.PhoneNumber,
                row.Request.RequestedOn,
                db.CoachingPeriods.Where(period => period.LinkId == row.Link.Id).Max(period => (DateOnly?)period.EndsOn)
                    ?? row.Request.PeriodEndsOn))
            .ToListAsync(cancellationToken);

        var students = await db.TrainerLinks.AsNoTracking()
            .Where(link => link.TrainerId == trainerId && link.EndedOn == null)
            .Join(db.Members, link => link.MemberId, member => member.Id, (link, member) => new { Link = link, Member = member })
            .OrderBy(pair => pair.Member.FullName)
            .Select(pair => new StudentResponse(
                pair.Member.Id,
                pair.Member.FullName,
                pair.Member.PhoneNumber,
                pair.Link.StartedOn,
                pair.Member.IsActive,
                db.CoachingPeriods.Where(period => period.LinkId == pair.Link.Id).Max(period => (DateOnly?)period.EndsOn),
                pair.Link.MovedToPastOn,
                db.FixedSchedules.Where(schedule => schedule.LinkId == pair.Link.Id).Max(schedule => (DateOnly?)schedule.EndsOn)))
            .ToListAsync(cancellationToken);

        var periodSoonDays = await CoachingPeriods.SoonDaysAsync(db, cancellationToken);

        var picks = await db.ScheduleRequests.AsNoTracking()
            .Include(request => request.Slots)
            .Where(request => request.TrainerId == trainerId && request.Status == ScheduleRequestStatus.Waiting)
            .Join(db.Members.Where(member => member.IsActive), request => request.MemberId, member => member.Id,
                (request, member) => new { Request = request, member.FullName, member.PhoneNumber })
            .OrderBy(pair => pair.Request.CreatedAt)
            .ToListAsync(cancellationToken);
        var scheduleRequests = picks
            .Select(pair => new ScheduleRequestItemResponse(
                pair.Request.MemberId, pair.FullName, pair.PhoneNumber, ScheduleRequestResponse.From(pair.Request)))
            .ToList();

        return new StudentsResponse(requests, renewals, students, periodSoonDays, scheduleRequests);
    }
}

/// <summary>A student's pick in «درخواست‌ها» (15.6d), with who sent it.</summary>
public sealed record ScheduleRequestItemResponse(Guid MemberId, string FullName, string PhoneNumber, ScheduleRequestResponse Request);

public sealed record StudentRequestResponse(Guid RequestId, Guid MemberId, string FullName, string PhoneNumber, DateOnly RequestedOn);

/// <param name="PeriodEndsOn">The coaching's last day now: the next period starts the day after it, or today once it is over.</param>
public sealed record RenewalRequestResponse(
    Guid RequestId, Guid MemberId, string FullName, string PhoneNumber, DateOnly RequestedOn, DateOnly PeriodEndsOn);

/// <param name="Since">The day the trainer accepted.</param>
/// <param name="IsActive">False once the desk has deactivated the member.</param>
/// <param name="PeriodEndsOn">The coaching period's last day (15.7h); <c>null</c> for a link made before it whose days left are not typed yet.</param>
/// <param name="MovedToPastOn">
/// The day the trainer moved this inactive student to «شاگردان قبلی» (15.7s); <c>null</c> while they
/// are not there. A «تمدید» clears it.
/// </param>
/// <param name="ScheduleEndsOn">
/// The last date of the link's latest «برنامهٔ ثابت» (15.7u); <c>null</c> when it never had one. One
/// before today is a program that is over, so the list marks the student «بدون سانس», as their
/// «برنامهٔ ثابت» shows none (<see cref="StudentScheduleResponse"/>).
/// </param>
public sealed record StudentResponse(
    Guid MemberId,
    string FullName,
    string PhoneNumber,
    DateOnly Since,
    bool IsActive,
    DateOnly? PeriodEndsOn,
    DateOnly? MovedToPastOn,
    DateOnly? ScheduleEndsOn);
