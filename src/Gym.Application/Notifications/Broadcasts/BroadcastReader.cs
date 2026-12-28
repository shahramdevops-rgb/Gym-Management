using Gym.Application.Common;
using Gym.Domain.Notifications;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Notifications.Broadcasts;

/// <summary>Broadcasts as their screens show them: with how their messages went, and the names of what they point at.</summary>
public static class BroadcastReader
{
    /// <summary>In the order given. A few queries for all of them, never one per broadcast.</summary>
    public static async Task<List<BroadcastResponse>> ReadAsync(
        IAppDbContext db, IReadOnlyCollection<SmsBroadcast> broadcasts, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(broadcasts);

        var counts = (await BroadcastCounts.ForAsync(db, [.. broadcasts.Select(broadcast => broadcast.Id)], cancellationToken))
            .ToLookup(count => count.BroadcastId);

        var memberIds = broadcasts.Select(broadcast => broadcast.MemberId).OfType<Guid>().Distinct().ToList();
        var members = memberIds.Count == 0
            ? []
            : await db.Members.Where(member => memberIds.Contains(member.Id))
                .ToDictionaryAsync(member => member.Id, member => member.FullName, cancellationToken);

        var codeIds = broadcasts.Select(broadcast => broadcast.DiscountCodeId).OfType<Guid>().Distinct().ToList();
        var codes = codeIds.Count == 0
            ? []
            : await db.DiscountCodes.Where(code => codeIds.Contains(code.Id))
                .ToDictionaryAsync(code => code.Id, code => code.Code, cancellationToken);

        return
        [
            .. broadcasts.Select(broadcast => BroadcastResponse.From(
                broadcast,
                [.. counts[broadcast.Id]],
                broadcast.MemberId is { } memberId ? members.GetValueOrDefault(memberId) : null,
                broadcast.DiscountCodeId is { } codeId ? codes.GetValueOrDefault(codeId) : null)),
        ];
    }

    public static async Task<BroadcastResponse> ReadAsync(IAppDbContext db, SmsBroadcast broadcast, CancellationToken cancellationToken) =>
        (await ReadAsync(db, [broadcast], cancellationToken)).Single();
}
