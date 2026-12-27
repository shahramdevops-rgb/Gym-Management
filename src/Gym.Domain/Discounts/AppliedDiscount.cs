namespace Gym.Domain.Discounts;

/// <summary>What one code takes off one plan's price, fixed once it is worked out (BUSINESS_RULES.md §3).</summary>
/// <param name="CodeId">The <see cref="DiscountCode"/> it came from.</param>
/// <param name="Amount">In Toman; more than 0 and less than the plan's full price.</param>
public sealed record AppliedDiscount(Guid CodeId, decimal Amount);
