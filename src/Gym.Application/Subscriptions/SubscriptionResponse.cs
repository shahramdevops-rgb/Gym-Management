using System.Text.Json.Serialization;

using Gym.Application.Payments;
using Gym.Domain.Payments;
using Gym.Domain.Subscriptions;

namespace Gym.Application.Subscriptions;

/// <param name="Status">Calculated for the gym's today when the response was built; never stored.</param>
/// <param name="IsSingleSession">One visit, today only (BUSINESS_RULES.md §4). The front desk shows
/// "تک‌جلسه‌ای" instead of a session count for these, because 1 of 1 is not progress worth a bar.
/// A plan has no name (§3): the frontend labels it from its days and sessions.</param>
/// <param name="IsFree">Given free by the Owner (BUSINESS_RULES.md §4 <i>Free plan</i>, task 6.5.39);
/// the profile shows «رایگان» instead of what is paid.</param>
/// <param name="FreeReason">The Owner's reason for a free plan; <c>null</c> for any other.</param>
/// <param name="Price">What is asked for it, a discount code's already taken off (§3 <i>Discount codes</i>).</param>
/// <param name="DiscountAmount">What the code took off; the full price is this and <see cref="Price"/> together. 0 without one.</param>
/// <param name="NetPaid">Payments minus refunds for this subscription (BUSINESS_RULES.md §4).</param>
/// <param name="PaidOnline">What of <see cref="NetPaid"/> was paid at the gateway, for the plan or later as a debt
/// (BUSINESS_RULES.md §17): cancelling it leaves that much to send back to the member's card.</param>
/// <param name="PaymentStatus">Calculated from <see cref="NetPaid"/> and <see cref="Price"/>; never stored.</param>
public sealed record SubscriptionResponse(
    Guid Id,
    Guid MemberId,
    decimal Price,
    int DurationDays,
    int TotalSessions,
    int UsedSessions,
    int RemainingSessions,
    DateOnly StartDate,
    DateOnly EndDate,
    [property: JsonConverter(typeof(JsonStringEnumConverter<SubscriptionStatus>))] SubscriptionStatus Status,
    DateOnly? FrozenSince,
    int TotalFrozenDays,
    DateTimeOffset? CancelledAt,
    string? CancellationReason,
    bool IsSingleSession,
    bool IsFree,
    string? FreeReason,
    decimal DiscountAmount,
    uint Version,
    DateTimeOffset CreatedAt,
    decimal NetPaid,
    decimal PaidOnline,
    [property: JsonConverter(typeof(JsonStringEnumConverter<PaymentStatus>))] PaymentStatus PaymentStatus)
{
    public static SubscriptionResponse From(Subscription subscription, DateOnly today, ItemMoney money)
    {
        ArgumentNullException.ThrowIfNull(subscription);
        ArgumentNullException.ThrowIfNull(money);

        return new SubscriptionResponse(
            subscription.Id,
            subscription.MemberId,
            subscription.Price,
            subscription.DurationDays,
            subscription.TotalSessions,
            subscription.UsedSessions,
            subscription.RemainingSessions,
            subscription.StartDate,
            subscription.EndDate,
            subscription.GetStatus(today),
            subscription.FrozenSince,
            subscription.TotalFrozenDays,
            subscription.CancelledAt,
            subscription.CancellationReason,
            subscription.IsSingleSession,
            subscription.IsFree,
            subscription.FreeReason,
            subscription.DiscountAmount,
            subscription.Version,
            subscription.CreatedAt,
            money.NetPaid,
            money.PaidOnline,
            PaymentStatusCalculator.Calculate(subscription.Price, money.NetPaid));
    }
}
