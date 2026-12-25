using Gym.Application.Common;
using Gym.Application.Payments;
using Gym.Application.Pricing;
using Gym.Domain.Common;
using Gym.Domain.Payments;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Wallets.UpdateWalletSettings;

/// <summary>
/// The Owner sets the wallet's switches and limits (BUSINESS_RULES.md §18 <i>The limits</i>). The audit
/// log keeps what they were before.
/// </summary>
/// <remarks>
/// Same two concurrency layers as the prices: the client's <c>Version</c> refuses an edit made on
/// stale settings, and <c>xmin</c> refuses a save that races another one.
/// </remarks>
public sealed class UpdateWalletSettingsHandler(IAppDbContext db, IOnlinePaymentPolicy gateway)
{
    public async Task<Result<WalletSettingsResponse>> Handle(
        UpdateWalletSettingsCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var settings = await WalletSettingsRow.ForUpdateAsync(db, cancellationToken);

        if (settings.Version != command.Version)
        {
            return Result.Failure<WalletSettingsResponse>(WalletErrors.SettingsChangedConcurrently);
        }

        var prices = await PriceLists.CurrentAsync(db, cancellationToken);
        var updated = settings.Update(command.IsEnabled, command.IsOnlineEnabled, command.ToLimits(), prices.LargestPlanPrice);
        if (updated.IsFailure)
        {
            return Result.Failure<WalletSettingsResponse>(updated.Error);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure<WalletSettingsResponse>(WalletErrors.SettingsChangedConcurrently);
        }

        return WalletSettingsResponse.From(
            settings, gateway.IsOpen, prices.LargestPlanPrice, await WalletLedger.IsUsedAsync(db, cancellationToken));
    }
}
