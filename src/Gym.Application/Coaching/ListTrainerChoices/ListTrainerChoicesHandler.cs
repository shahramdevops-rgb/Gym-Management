using Gym.Application.Common;
using Gym.Domain.Common;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Coaching.ListTrainerChoices;

/// <summary>
/// The trainers a member can pick on the site (BUSINESS_RULES.md §15): trainers now, each
/// with their title, years and photo (14.1). A member who is a trainer now is refused: a
/// trainer picks no trainer (task 15.7r), themselves included.
/// </summary>
public sealed class ListTrainerChoicesHandler(IAppDbContext db)
{
    public async Task<Result<IReadOnlyList<TrainerChoiceResponse>>> Handle(Guid siteAccountId, CancellationToken cancellationToken)
    {
        var member = await CoachingAccess.PickingMemberAsync(db, siteAccountId, cancellationToken);
        if (member.IsFailure)
        {
            return Result.Failure<IReadOnlyList<TrainerChoiceResponse>>(member.Error);
        }

        var trainers = await db.Trainers.AsNoTracking()
            .Where(trainer => trainer.Periods.Any(period => period.EndedOn == null))
            .OrderBy(trainer => trainer.FullName)
            .Select(trainer => new TrainerChoiceResponse(
                trainer.Id, trainer.FullName, trainer.Title, trainer.ExperienceYears, trainer.PhotoId))
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<TrainerChoiceResponse>>(trainers);
    }
}
