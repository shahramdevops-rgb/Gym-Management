using Gym.Application.Common;
using Gym.Domain.Coaching;
using Gym.Domain.Common;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Coaching.MoveStudentToPast;

/// <summary>
/// «به قبلی‌ها» (BUSINESS_RULES.md §15 <i>Past students</i>, task 15.7s): the trainer moves an inactive
/// student, one they feel will not renew, from «شاگردان غیرفعال» to «شاگردان قبلی». The link stays
/// open, the member is told nothing, and their «درخواست تمدید» still reaches the trainer.
/// </summary>
/// <remarks>
/// Under the coaching lock, as every change to a link, so a «تمدید» or the link's end cannot come in
/// between the read and the save.
/// </remarks>
public sealed class MoveStudentToPastHandler(IAppDbContext db, IGymCalendar calendar)
{
    public async Task<Result<StudentsResponse>> Handle(Guid siteAccountId, Guid memberId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        await db.LockCoachingAsync(cancellationToken);

        var trainer = await CoachingAccess.TrainerAsync(db, siteAccountId, cancellationToken);
        if (trainer.IsFailure)
        {
            return Result.Failure<StudentsResponse>(trainer.Error);
        }

        var link = await db.TrainerLinks
            .Include(row => row.Periods)
            .SingleOrDefaultAsync(
                row => row.MemberId == memberId && row.TrainerId == trainer.Value.Id && row.EndedOn == null,
                cancellationToken);
        if (link is null)
        {
            return Result.Failure<StudentsResponse>(CoachingErrors.StudentNotFound);
        }

        var moved = link.MoveToPast(calendar.Today());
        if (moved.IsFailure)
        {
            return Result.Failure<StudentsResponse>(moved.Error);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return await StudentsResponse.ForAsync(db, trainer.Value.Id, cancellationToken);
    }
}
