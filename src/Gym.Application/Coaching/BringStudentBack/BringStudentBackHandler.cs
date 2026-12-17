using Gym.Application.Common;
using Gym.Domain.Coaching;
using Gym.Domain.Common;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Coaching.BringStudentBack;

/// <summary>
/// «بازگرداندن» (BUSINESS_RULES.md §15 <i>Past students</i>, task 15.7s): the trainer takes a student
/// out of «شاگردان قبلی», back to «شاگردان غیرفعال». A «تمدید» brings one straight to «شاگردان من»
/// instead, with no need for this.
/// </summary>
/// <remarks>Under the coaching lock, as every change to a link.</remarks>
public sealed class BringStudentBackHandler(IAppDbContext db)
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

        var link = await db.TrainerLinks.SingleOrDefaultAsync(
            row => row.MemberId == memberId && row.TrainerId == trainer.Value.Id && row.EndedOn == null,
            cancellationToken);
        if (link is null)
        {
            return Result.Failure<StudentsResponse>(CoachingErrors.StudentNotFound);
        }

        var back = link.BringBack();
        if (back.IsFailure)
        {
            return Result.Failure<StudentsResponse>(back.Error);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return await StudentsResponse.ForAsync(db, trainer.Value.Id, cancellationToken);
    }
}
