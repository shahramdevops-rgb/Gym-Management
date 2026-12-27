using Gym.Application.Common;
using Gym.Domain.Payments;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.OnlinePayments;

/// <summary>
/// The one step the three refunders share when what is cancelled was paid at the gateway (BUSINESS_RULES.md
/// §17 <i>Cancelling and giving the money back</i>). Nobody at the desk can hand that money back: the Owner
/// sends it to the member's card afterwards, and until then «نیاز به اقدام» lists it.
/// </summary>
public static class OnlineRefunds
{
    /// <summary>
    /// Leaves <paramref name="refund"/> to be sent to the member's card when it gives back a payment «از
    /// درگاه», and does nothing for any other. The caller has just added it, holds the member's lock and saves.
    /// </summary>
    /// <param name="gatewayPaymentId">The payment it gives back; <c>null</c> when that was no gateway's.</param>
    public static async Task OweAsync(
        IAppDbContext db, Payment refund, Guid? gatewayPaymentId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(refund);

        if (gatewayPaymentId is not { } paymentId)
        {
            return;
        }

        var paid = await db.Payments.AsNoTracking().SingleAsync(payment => payment.Id == paymentId, cancellationToken);
        var purchase = await db.OnlinePayments.AsNoTracking().SingleAsync(
            online => online.PaymentId == paid.Id || online.Id == paid.SettlementId, cancellationToken);

        db.OnlineRefunds.Add(OnlineRefund.Owe(purchase, paid, refund));
    }
}
