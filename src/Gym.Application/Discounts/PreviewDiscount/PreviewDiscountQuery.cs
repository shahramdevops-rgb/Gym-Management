namespace Gym.Application.Discounts.PreviewDiscount;

/// <summary>Bound from the query string: <c>?code=YALDA&amp;sessionCount=12</c>.</summary>
/// <param name="Code">As it was typed.</param>
/// <param name="SessionCount">The plan it is for; its price follows (§3).</param>
public sealed record PreviewDiscountQuery(string Code, int SessionCount);
