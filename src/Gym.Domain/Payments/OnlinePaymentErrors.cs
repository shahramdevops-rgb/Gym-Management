using Gym.Domain.Common;

namespace Gym.Domain.Payments;

public static class OnlinePaymentErrors
{
    /// <summary>Buying online is closed by a setting until everything outside the code is ready (§17, roadmap 17.5).</summary>
    public static readonly Error Closed = Error.BusinessRule(
        "OnlinePayments.Closed",
        "Buying online is not open.");

    /// <summary>§17 <i>What is sold, to whom</i>: one plan waiting at most. The desk may still sell one.</summary>
    public static readonly Error PlanAlreadyWaiting = Error.BusinessRule(
        "OnlinePayments.PlanAlreadyWaiting",
        "The member already has a plan that has not started, so another cannot be bought online.");

    /// <summary>The gateway takes whole Rials between its own two limits.</summary>
    public static readonly Error AmountNotPayable = Error.BusinessRule(
        "OnlinePayments.AmountNotPayable",
        "The gateway cannot take this amount.");

    /// <summary>The gateway did not answer or refused to start the payment. Nothing was paid.</summary>
    public static readonly Error GatewayUnavailable = Error.BusinessRule(
        "OnlinePayments.GatewayUnavailable",
        "The payment gateway could not start the payment.");

    public static readonly Error NotFound = Error.NotFound(
        "OnlinePayments.NotFound",
        "Online payment not found.");
}
