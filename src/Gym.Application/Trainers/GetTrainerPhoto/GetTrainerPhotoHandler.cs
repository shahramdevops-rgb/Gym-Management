using Gym.Application.Common;
using Gym.Application.Common.Files;
using Gym.Domain.Common;
using Gym.Domain.Trainers;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Trainers.GetTrainerPhoto;

/// <summary>
/// A trainer photo's file, <c>large</c> or <c>small</c> (BUSINESS_RULES.md §15 <i>A trainer's card</i>).
/// Asked for without signing in, since an <c>img</c> element sends no token: the address is an id no
/// one can guess, and the photo is one the gym shows to the public anyway.
/// </summary>
/// <remarks>
/// Only a photo a trainer has now is served, so one replaced or removed is gone even if its file
/// outlived it.
/// </remarks>
public sealed class GetTrainerPhotoHandler(IAppDbContext db, IFileStore files)
{
    /// <summary>For the panel: any trainer's, stopped ones included.</summary>
    public Task<Result<Stream>> Handle(Guid photoId, string size, CancellationToken cancellationToken) =>
        OpenAsync(db.Trainers, photoId, size, cancellationToken);

    /// <summary>For the site: only someone who is a trainer now, as the members' list is.</summary>
    public Task<Result<Stream>> HandleForSite(Guid photoId, string size, CancellationToken cancellationToken) =>
        OpenAsync(
            db.Trainers.Where(trainer => trainer.Periods.Any(period => period.EndedOn == null)), photoId, size, cancellationToken);

    private async Task<Result<Stream>> OpenAsync(
        IQueryable<Trainer> trainers, Guid photoId, string size, CancellationToken cancellationToken)
    {
        if (size is not (TrainerPhoto.Large or TrainerPhoto.Small)
            || !await trainers.AnyAsync(trainer => trainer.PhotoId == photoId, cancellationToken))
        {
            return Result.Failure<Stream>(TrainerErrors.PhotoNotFound);
        }

        var stream = files.OpenRead(TrainerPhoto.KeyOf(photoId, size));
        return stream is null ? Result.Failure<Stream>(TrainerErrors.PhotoNotFound) : stream;
    }
}
