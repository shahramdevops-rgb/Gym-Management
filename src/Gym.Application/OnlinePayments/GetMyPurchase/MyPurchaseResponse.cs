using System.Text.Json.Serialization;

using Gym.Domain.Payments;

namespace Gym.Application.OnlinePayments.GetMyPurchase;

/// <param name="Status">
/// <c>Open</c> until the gateway has said what became of the money: the page asks again.
/// </param>
/// <param name="IsBeingVerified">
/// Still <c>Open</c>, but the bank has said it is paid: the member is told their money arrived and not
/// to pay again.
/// </param>
/// <param name="Amount">What is paid at the bank, a discount code's already taken off (§3 <i>Discount codes</i>).</param>
/// <param name="DiscountAmount">What the code took off; 0 without one.</param>
/// <param name="ReferenceNumber">The bank's reference, once paid.</param>
/// <param name="StartDate">The plan's first day, once paid: today, or after the plan the member has.</param>
/// <param name="EndDate">Its last day, that day included.</param>
public sealed record MyPurchaseResponse(
    Guid Id,
    [property: JsonConverter(typeof(JsonStringEnumConverter<OnlinePaymentStatus>))] OnlinePaymentStatus Status,
    bool IsBeingVerified,
    int SessionCount,
    int DurationDays,
    decimal Amount,
    decimal DiscountAmount,
    DateTimeOffset StartedAt,
    string? ReferenceNumber,
    DateOnly? StartDate,
    DateOnly? EndDate);
