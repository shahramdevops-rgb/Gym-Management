using Gym.Domain.Payments;

namespace Gym.Application.OnlinePayments.GetPlanOffer;

/// <summary>What the buying page needs before the member presses «پرداخت» (BUSINESS_RULES.md §17).</summary>
/// <param name="Refusal">
/// The code of the error buying would answer with now, so the page says why instead of offering a
/// button that fails; <c>null</c> when they can buy one way or the other: at the gateway, or from a
/// wallet that holds at least the smallest plan (§18). Asked again when they do.
/// </param>
/// <param name="CanPayOnline">Whether the gateway is open. While it is not, only the wallet is a way to pay.</param>
/// <param name="Wallet">
/// What the member has on their wallet; <c>null</c> when that is nothing, so the page does not speak of
/// it. A plan is paid from it whole or not at all.
/// </param>
/// <param name="SessionPrice">One session, in Toman; <c>null</c> until the Owner sets it.</param>
/// <param name="SuggestedSessions">The sessions of their latest plan, which the page starts from.</param>
/// <param name="StartDate">The first day of a plan bought now: today, or after the plan they have.</param>
/// <param name="Durations">§3's table, so the page never holds a copy of it.</param>
public sealed record PlanOfferResponse(
    string? Refusal,
    bool CanPayOnline,
    PlanOfferWallet? Wallet,
    decimal? SessionPrice,
    int MinSessions,
    int MaxSessions,
    int SuggestedSessions,
    DateOnly StartDate,
    IReadOnlyList<PlanDurationResponse> Durations);

/// <param name="CanBeCharged">The Owner's switch (§18): whether the desk takes a charge for what is missing.</param>
/// <param name="OnlineCharge">What one charge in the app may be; <c>null</c> while that is closed.</param>
/// <param name="PayableDebt">
/// What a charge would pay at once of the member's debts (§18 <i>By itself</i>), so it has to be charged on
/// top of what is missing for the plan.
/// </param>
public sealed record PlanOfferWallet(
    decimal Balance, bool CanBeCharged, OnlineChargeRange? OnlineCharge, decimal PayableDebt);

/// <param name="MaxSessions">Up to this many sessions, from the row before it.</param>
/// <param name="Days">What a plan of so many lasts.</param>
public sealed record PlanDurationResponse(int MaxSessions, int Days);
