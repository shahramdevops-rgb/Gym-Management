using Gym.Application.Common;
using Gym.Application.Payments;

namespace Gym.Application.Reports.GetWalletsHeld;

/// <summary>
/// «موجودی کیف پول اعضا»: what the gym holds on its members' wallets right now, whatever the
/// dashboard's range (BUSINESS_RULES.md §18 <i>In the reports</i>, roadmap 18.2). Owner only; the
/// endpoint's policy says so.
/// </summary>
/// <remarks>
/// The charges are in «دریافتی» and the net profit from the day they arrive. This is the other half
/// of that figure: how much of it is still the members', so it is not taken for money earned.
/// </remarks>
public sealed class GetWalletsHeldHandler(IAppDbContext db)
{
    public async Task<WalletsHeldResponse> Handle(CancellationToken cancellationToken) =>
        new(await WalletLedger.GetTotalHeldAsync(db, cancellationToken));
}
