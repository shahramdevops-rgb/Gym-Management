using Gym.Domain.Common;

namespace Gym.Domain.Discounts;

public static class DiscountErrors
{
    public static readonly Error CodeInvalid = Error.Validation(
        "Discounts.CodeInvalid",
        $"A code is {DiscountCode.CodeMinLength} to {DiscountCode.CodeMaxLength} Latin letters and digits.");

    public static readonly Error KindInvalid = Error.Validation(
        "Discounts.KindInvalid",
        "A discount is a percentage or an amount.");

    public static readonly Error PercentInvalid = Error.Validation(
        "Discounts.PercentInvalid",
        $"A percentage is a whole number from {DiscountCode.MinPercent} to {DiscountCode.MaxPercent}.");

    public static readonly Error AmountInvalid = Error.Validation(
        "Discounts.AmountInvalid",
        "A discount's amount is a whole number of Toman, above 0.");

    public static readonly Error LastDayInPast = Error.Validation(
        "Discounts.LastDayInPast",
        "A code's last day cannot be before today.");

    public static readonly Error MaxUsesInvalid = Error.Validation(
        "Discounts.MaxUsesInvalid",
        $"The most uses of a code is 1 to {DiscountCode.MaxMaxUses}.");

    public static readonly Error CodeAlreadyExists = Error.Conflict(
        "Discounts.CodeAlreadyExists",
        "There is a discount code with these letters already.");

    /// <summary>The Owner's list asked for a code that is not there.</summary>
    public static readonly Error CodeNotFound = Error.NotFound(
        "Discounts.CodeNotFound",
        "No such discount code.");

    // Why a code that was typed takes nothing off (BUSINESS_RULES.md §3 Discount codes).

    public static readonly Error NotFound = Error.BusinessRule(
        "Discounts.NotFound",
        "There is no discount code with these letters.");

    public static readonly Error Stopped = Error.BusinessRule(
        "Discounts.Stopped",
        "This discount code was stopped.");

    public static readonly Error Expired = Error.BusinessRule(
        "Discounts.Expired",
        "This discount code's last day has passed.");

    public static readonly Error NotForThisMember = Error.BusinessRule(
        "Discounts.NotForThisMember",
        "This discount code is for another member.");

    public static readonly Error AlreadyUsed = Error.BusinessRule(
        "Discounts.AlreadyUsed",
        "This member has used this discount code before.");

    public static readonly Error UsedUp = Error.BusinessRule(
        "Discounts.UsedUp",
        "All the uses of this discount code are taken.");

    public static readonly Error CoversTheWholePrice = Error.BusinessRule(
        "Discounts.CoversTheWholePrice",
        "This discount is as large as the plan's price. A plan for nothing is the Owner's free plan.");
}
