using Gym.Application.Coaching;
using Gym.Application.Common;
using Gym.Domain.Bookings;
using Gym.Domain.Common;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Bookings.SetSelfPick;

/// <summary>
/// The trainer lets one student pick their own sessions, up to a number a week, or takes it back
/// (BUSINESS_RULES.md §15 <i>The student picks their sessions</i>, task 15.6d). Only with a coaching
/// period, since the program runs to its last day. Taking it back closes a pick still waiting.
/// </summary>
/// <remarks>Under the coaching lock and the trainer's, in that order, as every other change to a student's sessions.</remarks>
public sealed class SetSelfPickHandler(IAppDbContext db, IGymCalendar calendar)
{
    public async Task<Result<StudentScheduleResponse>> Handle(
        Guid siteAccountId, Guid memberId, SetSelfPickCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        await db.LockCoachingAsync(cancellationToken);

        var trainer = await CoachingAccess.TrainerAsync(db, siteAccountId, cancellationToken);
        if (trainer.IsFailure)
        {
            return Result.Failure<StudentScheduleResponse>(trainer.Error);
        }

        await db.LockTrainerAsync(trainer.Value.Id, cancellationToken);

        var link = await db.TrainerLinks
            .Include(row => row.Periods)
            .SingleOrDefaultAsync(row => row.TrainerId == trainer.Value.Id && row.MemberId == memberId && row.EndedOn == null, cancellationToken);
        if (link is null)
        {
            return Result.Failure<StudentScheduleResponse>(BookingErrors.NotAStudent);
        }

        if (command.PerWeek is { } perWeek)
        {
            var allowed = link.AllowSelfPick(perWeek);
            if (allowed.IsFailure)
            {
                return Result.Failure<StudentScheduleResponse>(allowed.Error);
            }
        }
        else
        {
            link.StopSelfPick();
            await ScheduleRequests.CloseWaitingAsync(db, link.Id, ScheduleRequestStatus.PermissionStopped, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return await StudentScheduleResponse.ForAsync(db, link, calendar.Today(), calendar.TimeOfDay(), cancellationToken);
    }
}
