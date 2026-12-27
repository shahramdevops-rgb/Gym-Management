namespace Gym.Application.Discounts;

/// <summary>The database's names for the rules of a discount code (BUSINESS_RULES.md §3).</summary>
public static class DiscountConstraints
{
    public const string UniqueCode = "ix_discount_codes_code";

    /// <summary>One plan per member and code, not counting cancelled ones.</summary>
    public const string OneUsePerMember = "ix_subscriptions_discount_code_member";
}
