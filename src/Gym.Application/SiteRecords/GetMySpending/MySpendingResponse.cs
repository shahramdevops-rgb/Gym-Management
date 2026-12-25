using System.Text.Json.Serialization;

using Gym.Application.Reports;

namespace Gym.Application.SiteRecords.GetMySpending;

/// <summary>What the member paid the gym in a range of days (BUSINESS_RULES.md §15 <i>What the month cost</i>).</summary>
/// <param name="Total">Payments less refunds; negative when more was given back than paid.</param>
/// <param name="Parts">The same money by what it was for, only those with something in them.</param>
public sealed record MySpendingResponse(decimal Total, IReadOnlyList<MySpendingPartResponse> Parts);

/// <param name="Amount">Payments less refunds, never zero; negative when more was given back.</param>
public sealed record MySpendingPartResponse(
    [property: JsonConverter(typeof(JsonStringEnumConverter<RevenueSource>))] RevenueSource Source,
    decimal Amount);
