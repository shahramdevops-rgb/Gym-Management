using Gym.Application.Common;
using Gym.Application.Payments;
using Gym.Application.Pricing;

namespace Gym.Application.Wallets.GetWalletSettings;

/// <summary>
/// The wallet's switches and limits (BUSINESS_RULES.md §18). Owner and Staff: the settings screen shows
/// them to the Owner, and the desk needs to know whether it may charge, and how much.
/// </summary>
public sealed class GetWalletSettingsHandler(IAppDbContext db, IOnlinePaymentPolicy gateway)
{
    public async Task<WalletSettingsResponse> Handle(CancellationToken cancellationToken)
    {
        var settings = await WalletSettingsRow.CurrentAsync(db, cancellationToken);
        var prices = await PriceLists.CurrentAsync(db, cancellationToken);

        return WalletSettingsResponse.From(
            settings, gateway.IsOpen, prices.LargestPlanPrice, await WalletLedger.IsUsedAsync(db, cancellationToken));
    }
}
