using Gym.Application.Common;
using Gym.Application.Common.Files;
using Gym.Domain.Common;
using Gym.Domain.Trainers;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Trainers.RemoveTrainerPhoto;

/// <summary>
/// The Owner takes a trainer's photo off (BUSINESS_RULES.md §15 <i>A trainer's card</i>); a trainer with
/// none stays as they are. A photo is no financial record, so it is really removed.
/// </summary>
/// <remarks>The row goes first, then the files (<see cref="IFileStore"/>).</remarks>
public sealed class RemoveTrainerPhotoHandler(IAppDbContext db, IFileStore files, IGymCalendar calendar)
{
    public async Task<Result<TrainerResponse>> Handle(Guid id, CancellationToken cancellationToken)
    {
        var trainer = await db.Trainers.Include(row => row.Periods).SingleOrDefaultAsync(row => row.Id == id, cancellationToken);
        if (trainer is null)
        {
            return Result.Failure<TrainerResponse>(TrainerErrors.NotFound);
        }

        if (trainer.Photo is { } photo)
        {
            trainer.RemovePhoto();
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                return Result.Failure<TrainerResponse>(TrainerErrors.ChangedConcurrently);
            }

            await files.DeleteAsync(photo.LargeKey, CancellationToken.None);
            await files.DeleteAsync(photo.SmallKey, CancellationToken.None);
        }

        return await TrainerResponse.ForAsync(db, trainer, calendar.Today(), cancellationToken);
    }
}
