namespace Gym.Application.Discounts.PreviewDiscount;

/// <summary>A plan's price with a code, before it is asked for (BUSINESS_RULES.md §3 <i>Discount codes</i>).</summary>
/// <param name="Code">The code as the gym writes it.</param>
/// <param name="FullPrice">The plan's price without it.</param>
/// <param name="DiscountAmount">What the code takes off.</param>
/// <param name="Price">What is left to pay.</param>
public sealed record DiscountedPriceResponse(string Code, decimal FullPrice, decimal DiscountAmount, decimal Price);
