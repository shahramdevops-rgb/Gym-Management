using Gym.Application.Coaching;
using Gym.Application.Common;
using Gym.Domain.Bookings;
using Gym.Domain.Common;

namespace Gym.Application.Bookings.DeclineScheduleRequest;

/// <summary>
/// «رد»: the trainer declines the program a student picked (BUSINESS_RULES.md §15 <i>The student
/// picks their sessions</i>, task 15.6d). Asks nothing, since the student may pick again; they read
/// «برنامه‌ات تأیید نشد» until they do, or until a program is saved for them.
/// </summary>
public sealed class DeclineScheduleRequestHandler(IAppDbContext db, IGymCalendar calendar)
{
    public async Task<Result<StudentsResponse>> Handle(Guid siteAccountId, Guid requestId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        await db.LockCoachingAsync(cancellationToken);

        var trainer = await CoachingAccess.TrainerAsync(db, siteAccountId, cancellationToken);
        if (trainer.IsFailure)
        {
            return Result.Failure<StudentsResponse>(trainer.Error);
        }

        var request = await ScheduleRequests.OfTrainerAsync(db, trainer.Value.Id, requestId, cancellationToken);
        if (request is null)
        {
            return Result.Failure<StudentsResponse>(BookingErrors.ScheduleRequestNotFound);
        }

        var declined = request.Decline(calendar.Today());
        if (declined.IsFailure)
        {
            return Result.Failure<StudentsResponse>(declined.Error);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return await StudentsResponse.ForAsync(db, trainer.Value.Id, cancellationToken);
    }
}
