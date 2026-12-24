using Gym.Application.Reports;

namespace Gym.Application.SiteRecords.GetMySpending;

/// <summary>The range rules every report shares (<see cref="ReportRangeValidator{TQuery}"/>).</summary>
public sealed class GetMySpendingValidator : ReportRangeValidator<GetMySpendingQuery>;
