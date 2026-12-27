namespace Gym.Application.OnlinePayments.GetPlanOffer;

/// <summary>What the buying page needs before the member presses «پرداخت» (BUSINESS_RULES.md §17).</summary>
/// <param name="Refusal">
/// The code of the error buying would answer with now, so the page says why instead of offering a
/// button that fails; <c>null</c> when they can buy. Asked again when they do.
/// </param>
/// <param name="SessionPrice">One session, in Toman; <c>null</c> until the Owner sets it.</param>
/// <param name="SuggestedSessions">The sessions of their latest plan, which the page starts from.</param>
/// <param name="StartDate">The first day of a plan bought now: today, or after the plan they have.</param>
/// <param name="Durations">§3's table, so the page never holds a copy of it.</param>
public sealed record PlanOfferResponse(
    string? Refusal,
    decimal? SessionPrice,
    int MinSessions,
    int MaxSessions,
    int SuggestedSessions,
    DateOnly StartDate,
    IReadOnlyList<PlanDurationResponse> Durations);

/// <param name="MaxSessions">Up to this many sessions, from the row before it.</param>
/// <param name="Days">What a plan of so many lasts.</param>
public sealed record PlanDurationResponse(int MaxSessions, int Days);
