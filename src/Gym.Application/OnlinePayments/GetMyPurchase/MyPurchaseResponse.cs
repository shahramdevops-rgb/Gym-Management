using System.Text.Json.Serialization;

using Gym.Domain.Payments;

namespace Gym.Application.OnlinePayments.GetMyPurchase;

/// <param name="Purpose">What it pays for: a plan, what the member owes (§17), or a charge of their wallet (§18).</param>
/// <param name="Status">
/// <c>Open</c> until the gateway has said what became of the money: the page asks again.
/// </param>
/// <param name="IsBeingVerified">
/// Still <c>Open</c>, but the bank has said it is paid: the member is told their money arrived and not
/// to pay again.
/// </param>
/// <param name="SessionCount">What a plan sells; <c>null</c>, as its days are, for anything else.</param>
/// <param name="Amount">What is paid at the bank, a discount code's already taken off (§3 <i>Discount codes</i>).</param>
/// <param name="DiscountAmount">What the code took off; 0 without one.</param>
/// <param name="ReferenceNumber">The bank's reference, once paid.</param>
/// <param name="StartDate">The plan's first day, once paid: today, or after the plan the member has.</param>
/// <param name="EndDate">Its last day, that day included.</param>
/// <param name="WalletBalance">What is on the wallet now, once a charge is paid; <c>null</c> for anything else.</param>
/// <param name="SettledDebt">
/// Once paid: what a charge paid at once of the member's debts (§18 <i>By itself</i>), or what the payment of
/// a debt paid of it. The latter is less than <paramref name="Amount"/> only when a part was no longer owed
/// by then and went on the wallet. <c>null</c> for a plan.
/// </param>
/// <param name="RemainingDebt">All the member still owes now, once a debt is paid; <c>null</c> for anything else.</param>
public sealed record MyPurchaseResponse(
    Guid Id,
    [property: JsonConverter(typeof(JsonStringEnumConverter<OnlinePaymentPurpose>))] OnlinePaymentPurpose Purpose,
    [property: JsonConverter(typeof(JsonStringEnumConverter<OnlinePaymentStatus>))] OnlinePaymentStatus Status,
    bool IsBeingVerified,
    int? SessionCount,
    int? DurationDays,
    decimal Amount,
    decimal DiscountAmount,
    DateTimeOffset StartedAt,
    string? ReferenceNumber,
    DateOnly? StartDate,
    DateOnly? EndDate,
    decimal? WalletBalance,
    decimal? SettledDebt,
    decimal? RemainingDebt);
