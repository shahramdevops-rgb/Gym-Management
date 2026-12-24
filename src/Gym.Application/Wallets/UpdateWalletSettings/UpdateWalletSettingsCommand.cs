using Gym.Domain.Payments;

namespace Gym.Application.Wallets.UpdateWalletSettings;

/// <summary>The switch and the three limits at once, as the settings form sends them.</summary>
/// <param name="Version">The <c>version</c> from the settings as they were read before editing.</param>
public sealed record UpdateWalletSettingsCommand(
    bool IsEnabled,
    decimal? MinCharge,
    decimal? MaxCharge,
    decimal? MaxBalance,
    uint Version)
{
    public WalletLimits ToLimits() => new(MinCharge, MaxCharge, MaxBalance);
}
