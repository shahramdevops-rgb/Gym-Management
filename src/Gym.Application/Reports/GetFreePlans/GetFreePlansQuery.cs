namespace Gym.Application.Reports.GetFreePlans;

/// <summary>
/// Bound from the query string: <c>GET /api/reports/free-plans?from=2026-11-01&amp;to=2026-11-19</c>
/// (BUSINESS_RULES.md §12 <i>Free plans</i>, task 6.5.39).
/// </summary>
public sealed record GetFreePlansQuery(DateOnly? From = null, DateOnly? To = null) : IReportRangeQuery;
