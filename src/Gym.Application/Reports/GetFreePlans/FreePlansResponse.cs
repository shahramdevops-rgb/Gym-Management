using System.Text.Json.Serialization;

using Gym.Domain.Subscriptions;

namespace Gym.Application.Reports.GetFreePlans;

/// <summary>
/// The free plans given in a range (BUSINESS_RULES.md §12 <i>Free plans</i>, task 6.5.39), newest
/// first. They are left out of every other figure of the dashboard, so this is where they are seen.
/// </summary>
public sealed record FreePlansResponse(DateOnly From, DateOnly To, IReadOnlyList<FreePlanResponse> Plans);

/// <param name="GivenAt">When the Owner gave it, the moment the plan was saved («تاریخ فروش», §4).</param>
/// <param name="Status">Calculated for the gym's today, as everywhere (§4).</param>
/// <param name="Reason">Why the Owner gave it free.</param>
public sealed record FreePlanResponse(
    Guid SubscriptionId,
    Guid MemberId,
    string FullName,
    string PhoneNumber,
    int TotalSessions,
    int UsedSessions,
    DateOnly StartDate,
    DateOnly EndDate,
    [property: JsonConverter(typeof(JsonStringEnumConverter<SubscriptionStatus>))] SubscriptionStatus Status,
    string Reason,
    DateTimeOffset GivenAt);
