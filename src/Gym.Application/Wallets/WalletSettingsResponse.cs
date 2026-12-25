using Gym.Domain.Payments;

namespace Gym.Application.Wallets;

/// <summary>The wallet's switches and limits (BUSINESS_RULES.md §18 <i>The limits</i>).</summary>
/// <param name="IsOnlineEnabled">The Owner's second switch: members charge their wallets in the app.</param>
/// <param name="IsGatewayOpen">
/// Whether the gateway itself takes payments (§17, roadmap 17.5). While it does not, the second switch
/// opens nothing, and the settings screen says so.
/// </param>
/// <param name="MinCharge">The least of one charge; <c>null</c> until the Owner sets it, as the other two.</param>
/// <param name="MaxBalance">The most a wallet may hold, as the Owner set it.</param>
/// <param name="LargestPlanPrice">
/// What the largest plan costs today, <c>null</c> without a session price. A wallet may always hold
/// this much, so when it is above <paramref name="MaxBalance"/> it is the limit that counts.
/// </param>
/// <param name="IsUsed">
/// Whether any wallet has ever been charged. The panel shows the wallet once it is switched on, and
/// keeps showing what was done with it after it is switched off again.
/// </param>
/// <param name="Version">Sent back with an edit, so an edit made on stale settings is refused.</param>
public sealed record WalletSettingsResponse(
    bool IsEnabled,
    bool IsOnlineEnabled,
    bool IsGatewayOpen,
    decimal? MinCharge,
    decimal? MaxCharge,
    decimal? MaxBalance,
    decimal? LargestPlanPrice,
    bool IsUsed,
    uint Version)
{
    public static WalletSettingsResponse From(WalletSettings settings, bool isGatewayOpen, decimal? largestPlanPrice, bool isUsed)
    {
        ArgumentNullException.ThrowIfNull(settings);

        return new WalletSettingsResponse(
            settings.IsEnabled,
            settings.IsOnlineEnabled,
            isGatewayOpen,
            settings.MinCharge,
            settings.MaxCharge,
            settings.MaxBalance,
            largestPlanPrice,
            isUsed,
            settings.Version);
    }
}
