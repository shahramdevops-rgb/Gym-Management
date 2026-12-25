using Gym.Application.Common;
using Gym.Application.Common.Files;
using Gym.Domain.Common;
using Gym.Domain.Trainers;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Trainers.SetTrainerPhoto;

/// <summary>
/// The Owner gives a trainer a photo, in place of the one they had (BUSINESS_RULES.md §15 <i>A
/// trainer's card</i>): checked and re-encoded to WebP without its EXIF data, as a product's is.
/// </summary>
/// <remarks>
/// The new files are written before the row and removed again if it cannot be saved, and the old
/// photo's files go only after it is, so a row never points at a missing file (<see cref="IFileStore"/>).
/// </remarks>
public sealed class SetTrainerPhotoHandler(IAppDbContext db, IImageProcessor images, IFileStore files, IGymCalendar calendar)
{
    public async Task<Result<TrainerResponse>> Handle(Guid id, Stream? content, long length, CancellationToken cancellationToken)
    {
        if (content is null || length <= 0)
        {
            return Result.Failure<TrainerResponse>(PhotoErrors.Required);
        }

        if (length > IImageProcessor.MaxUploadBytes)
        {
            return Result.Failure<TrainerResponse>(PhotoErrors.TooLarge);
        }

        var trainer = await db.Trainers.Include(row => row.Periods).SingleOrDefaultAsync(row => row.Id == id, cancellationToken);
        if (trainer is null)
        {
            return Result.Failure<TrainerResponse>(TrainerErrors.NotFound);
        }

        var processed = await images.ProcessAsync(content, cancellationToken);
        if (processed.IsFailure)
        {
            return Result.Failure<TrainerResponse>(processed.Error);
        }

        var image = processed.Value;
        var old = trainer.Photo;
        var photo = trainer.ChangePhoto(image.Width, image.Height);
        await files.SaveAsync(photo.LargeKey, image.Large, cancellationToken);
        await files.SaveAsync(photo.SmallKey, image.Small, cancellationToken);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            await DeleteFilesAsync(photo);
            return Result.Failure<TrainerResponse>(TrainerErrors.ChangedConcurrently);
        }
        catch
        {
            await DeleteFilesAsync(photo);
            throw;
        }

        if (old is not null)
        {
            await DeleteFilesAsync(old);
        }

        return await TrainerResponse.ForAsync(db, trainer, calendar.Today(), cancellationToken);
    }

    // Not the request's token: the files must go even when the request was cancelled.
    private async Task DeleteFilesAsync(TrainerPhoto photo)
    {
        await files.DeleteAsync(photo.LargeKey, CancellationToken.None);
        await files.DeleteAsync(photo.SmallKey, CancellationToken.None);
    }
}
