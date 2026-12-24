using Gym.Application.Common;

namespace Gym.Application.Pricing.GetSitePrices;

/// <summary>
/// The price of a session for the gym's public page (BUSINESS_RULES.md §17 <i>Where a plan is
/// bought</i>): the one on the settings screen, so the page never says an old price.
/// </summary>
public sealed class GetSitePricesHandler(IAppDbContext db)
{
    public async Task<SitePricesResponse> Handle(CancellationToken cancellationToken)
    {
        var prices = await PriceLists.CurrentAsync(db, cancellationToken);

        return new SitePricesResponse(prices.SessionPrice);
    }
}
