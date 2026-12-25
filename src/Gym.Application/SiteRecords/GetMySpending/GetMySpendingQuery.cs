using Gym.Application.Reports;

namespace Gym.Application.SiteRecords.GetMySpending;

/// <summary>
/// Bound from the query string: <c>GET /api/site/me/spending?from=2026-12-22&amp;to=2027-01-20</c>, the
/// first and last day of a Jalali month, both inclusive, in the gym's time zone. The app turns the
/// month into dates, as it does everywhere: the backend keeps Gregorian dates only.
/// </summary>
public sealed record GetMySpendingQuery(DateOnly? From = null, DateOnly? To = null) : IReportRangeQuery;
