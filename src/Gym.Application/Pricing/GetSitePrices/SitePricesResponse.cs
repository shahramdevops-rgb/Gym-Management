namespace Gym.Application.Pricing.GetSitePrices;

/// <summary>What the gym's public page may say about prices (BUSINESS_RULES.md §17).</summary>
/// <remarks>
/// Not <see cref="PricesResponse"/>, which is the panel's: that one carries the single visit's
/// price, not sold online, and the version an edit needs. A stranger gets the one number the page
/// shows, so a field added for the panel never reaches the public address by itself.
/// </remarks>
/// <param name="SessionPrice">One session of a plan, in Toman; <c>null</c> until the Owner sets it.</param>
public sealed record SitePricesResponse(decimal? SessionPrice);
