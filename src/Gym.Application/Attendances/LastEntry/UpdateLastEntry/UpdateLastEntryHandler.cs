using Gym.Application.Common;
using Gym.Domain.Attendances;
using Gym.Domain.Common;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Attendances.LastEntry.UpdateLastEntry;

/// <summary>
/// The Owner sets the last entry of each day (BUSINESS_RULES.md §7 <i>Last entry</i>). The audit
/// log keeps what the times were before.
/// </summary>
/// <remarks>
/// Same two concurrency layers as the prices: the client's <c>Version</c> refuses an edit made on
/// stale times, and <c>xmin</c> refuses a save that races another one.
/// </remarks>
public sealed class UpdateLastEntryHandler(IAppDbContext db)
{
    public async Task<Result<LastEntryResponse>> Handle(UpdateLastEntryCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var schedule = await LastEntrySchedules.ForUpdateAsync(db, cancellationToken);

        if (schedule.Version != command.Version)
        {
            return Result.Failure<LastEntryResponse>(LastEntryErrors.ChangedConcurrently);
        }

        var updated = schedule.Update(command.ToTimes());
        if (updated.IsFailure)
        {
            return Result.Failure<LastEntryResponse>(updated.Error);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure<LastEntryResponse>(LastEntryErrors.ChangedConcurrently);
        }

        return LastEntryResponse.From(schedule);
    }
}
