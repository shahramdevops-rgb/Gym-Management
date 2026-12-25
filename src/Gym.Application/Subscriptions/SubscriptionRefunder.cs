using Gym.Application.Common;
using Gym.Application.Payments;
using Gym.Domain.Payments;
using Gym.Domain.Subscriptions;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Subscriptions;

/// <summary>
/// Gives back the money taken against a subscription that is being cancelled (BUSINESS_RULES.md
/// §4 <i>Cancel</i>, roadmap 6.5.37) — the subscription's twin of <c>CafeOrderRefunder</c> and
/// <c>ServiceChargeRefunder</c>. Cancelling is the only way a subscription is refunded (§5).
/// </summary>
/// <remarks>
/// <b>Money goes back the way it came</b>: one refund per payment method still in credit, so cash
/// comes back as cash, a card payment is reversed on the card and what the member's wallet paid is on
/// it again (§18), and no caller has to ask which method to use. Money paid online goes back to the
/// card it came from, by a transfer the Owner makes after the cancel and then records (§17).
/// </remarks>
public static class SubscriptionRefunder
{
    /// <summary>
    /// Adds a refund per payment method still in credit for <paramref name="subscription"/>,
    /// carrying its cancellation reason, and returns their total. Nothing is added when nothing was
    /// paid. The caller has cancelled the subscription, holds the member's lock, and saves.
    /// </summary>
    public static async Task<decimal> RefundNetPaidAsync(
        IAppDbContext db, Subscription subscription, Guid userId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(subscription);

        var netPaidByMethod = await PaymentLedger.GetNetPaidByMethodForSubscriptionAsync(db, subscription.Id, cancellationToken);

        var refunded = 0m;

        foreach (var row in netPaidByMethod)
        {
            var refund = Payment.RegisterRefundForSubscription(
                subscription.Id, row.NetPaid, row.Method, referenceNumber: null, subscription.CancellationReason!, userId, now,
                WalletSpending.WalletOf(row.Method, subscription.MemberId));

            // The amount comes from rows this application wrote, each already within the money
            // rules, and the reason passed the cancel's own length check, so a failure here is a
            // bug rather than something a user can cause.
            if (refund.IsFailure)
            {
                throw new InvalidOperationException(
                    $"Refunding a cancelled subscription produced an invalid payment: {refund.Error.Code}.");
            }

            db.Payments.Add(refund.Value);
            refunded += row.NetPaid;

            if (row.Method == PaymentMethod.Online)
            {
                await OweOnlineRefundAsync(db, subscription.Id, refund.Value.Id, cancellationToken);
            }
        }

        return refunded;
    }

    /// <summary>
    /// Nobody at the desk can hand back what was paid at the bank: the Owner sends it to the member's
    /// card afterwards (BUSINESS_RULES.md §17 <i>Cancelling and giving the money back</i>). The purchase
    /// keeps the refund until then, which is what «نیاز به اقدام» lists.
    /// </summary>
    private static async Task OweOnlineRefundAsync(
        IAppDbContext db, Guid subscriptionId, Guid refundId, CancellationToken cancellationToken)
    {
        // Exactly one: a plan bought online is paid whole by its one purchase (§17).
        var purchase = await db.OnlinePayments.SingleAsync(
            online => db.Payments.Any(payment => payment.Id == online.PaymentId && payment.SubscriptionId == subscriptionId),
            cancellationToken);

        purchase.OweRefund(refundId);
    }
}
