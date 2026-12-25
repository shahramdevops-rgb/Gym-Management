using Gym.Domain.Payments;

namespace Gym.Application.Wallets.UpdateWalletSettings;

/// <summary>The two switches and the three limits at once, as the settings form sends them.</summary>
/// <param name="IsOnlineEnabled">Charging in the app, through the gateway; off whenever the wallet is.</param>
/// <param name="Version">The <c>version</c> from the settings as they were read before editing.</param>
public sealed record UpdateWalletSettingsCommand(
    bool IsEnabled,
    bool IsOnlineEnabled,
    decimal? MinCharge,
    decimal? MaxCharge,
    decimal? MaxBalance,
    uint Version)
{
    public WalletLimits ToLimits() => new(MinCharge, MaxCharge, MaxBalance);
}
