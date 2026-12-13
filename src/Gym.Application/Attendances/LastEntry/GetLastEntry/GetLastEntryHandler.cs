using Gym.Application.Common;

namespace Gym.Application.Attendances.LastEntry.GetLastEntry;

/// <summary>
/// The last entry of each day (BUSINESS_RULES.md §7 <i>Last entry</i>). Owner and Staff: the
/// settings screen shows them to the Owner, and the desk's map says when today's has passed.
/// </summary>
public sealed class GetLastEntryHandler(IAppDbContext db)
{
    public async Task<LastEntryResponse> Handle(CancellationToken cancellationToken) =>
        LastEntryResponse.From(await LastEntrySchedules.CurrentAsync(db, cancellationToken));
}
