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
    /// The kind of the service charge paid for; <c>null</c> when it is not for one.
    /// </param>
    /// <param name="isCafeOrder">
    /// Whether it is for a cafe order. A payment is on at most one thing (BUSINESS_RULES.md §5, a check
    /// constraint), and one on none of the three is a wallet's charge (§18), which must not be read as
    /// the cafe's.
    /// </param>
    public static RevenueSource Of(bool? isSingleSession, ServiceChargeKind? serviceKind, bool isCafeOrder) =>
        (isSingleSession, serviceKind) switch
        {
            (true, _) => RevenueSource.SingleSession,
            (false, _) => RevenueSource.Membership,
            (null, ServiceChargeKind.Cardio) => RevenueSource.Cardio,
            (null, ServiceChargeKind.Miscellaneous) => RevenueSource.Miscellaneous,
            (null, ServiceChargeKind.Analysis) => RevenueSource.Analysis,
            (null, ServiceChargeKind.Other) => RevenueSource.Other,
            (null, null) => isCafeOrder ? RevenueSource.Cafe : RevenueSource.WalletCharge,
            _ => throw new UnreachableException($"Service charge kind {serviceKind} has no revenue source."),
        };
}
