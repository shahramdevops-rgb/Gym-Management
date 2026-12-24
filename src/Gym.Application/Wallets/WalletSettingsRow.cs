using Gym.Application.Common;
using Gym.Domain.Payments;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Wallets;

/// <summary>Reading the one wallet settings row, in one place, for the settings screen and every charge.</summary>
/// <remarks>
/// The row always exists: the migration seeds it and nothing deletes it. A missing row is a broken
/// database, not a business answer, so <c>SingleAsync</c> throws rather than returning an error.
/// </remarks>
public static class WalletSettingsRow
{
    /// <summary>Tracked, for the edit.</summary>
    public static Task<WalletSettings> ForUpdateAsync(IAppDbContext db, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);

        return db.WalletSettings.SingleAsync(settings => settings.Id == WalletSettings.TheId, cancellationToken);
    }

    /// <summary>Not tracked, for reading.</summary>
    public static Task<WalletSettings> CurrentAsync(IAppDbContext db, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);

        return db.WalletSettings.AsNoTracking()
            .SingleAsync(settings => settings.Id == WalletSettings.TheId, cancellationToken);
    }
}
