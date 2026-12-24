using System.Diagnostics;

using Gym.Domain.ServiceCharges;

namespace Gym.Application.Reports;

/// <summary>Which <see cref="RevenueSource"/> a payment belongs to, by what it was paid for.</summary>
public static class RevenueSources
{
    /// <param name="isSingleSession">
    /// Whether the plan paid for is a single visit; <c>null</c> when the payment is not for a plan.
    /// </param>
    /// <param name="serviceKind">
    /// The kind of the service charge paid for; <c>null</c> when it is not for one. Neither a plan nor
    /// a charge is a cafe purchase: a payment belongs to exactly one thing (BUSINESS_RULES.md §5).
    /// </param>
    public static RevenueSource Of(bool? isSingleSession, ServiceChargeKind? serviceKind) =>
        (isSingleSession, serviceKind) switch
        {
            (true, _) => RevenueSource.SingleSession,
            (false, _) => RevenueSource.Membership,
            (null, ServiceChargeKind.Cardio) => RevenueSource.Cardio,
            (null, ServiceChargeKind.Miscellaneous) => RevenueSource.Miscellaneous,
            (null, ServiceChargeKind.Analysis) => RevenueSource.Analysis,
            (null, ServiceChargeKind.Other) => RevenueSource.Other,
            (null, null) => RevenueSource.Cafe,
            _ => throw new UnreachableException($"Service charge kind {serviceKind} has no revenue source."),
        };
}
