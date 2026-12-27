using Gym.Domain.Common;

namespace Gym.Domain.Payments;

/// <summary>
/// Money paid at the gateway that the gym has to send back (BUSINESS_RULES.md §17 <i>Cancelling and giving
/// the money back</i>): what it paid for was cancelled, the refund is in the books, and the Owner still has
/// to transfer it to the member's card. A row of its own rather than columns of the
/// <see cref="OnlinePayment"/>, since one payment may have paid several debts and only one of them be
/// cancelled.
/// </summary>
public sealed class OnlineRefund : Entity
{
    // For EF Core.
    private OnlineRefund()
    {
    }

    /// <summary>The purchase the money came by: whose card it goes back to, and the bank's reference.</summary>
    public Guid OnlinePaymentId { get; private set; }

    /// <summary>The <see cref="Payment"/> being given back.</summary>
    public Guid PaymentId { get; private set; }

    /// <summary>The refund written as the item was cancelled, which is when the books counted it.</summary>
    public Guid RefundPaymentId { get; private set; }

    /// <summary>The bank's tracking number of the transfer that gave the money back.</summary>
    public string? TrackingNumber { get; private set; }

    /// <summary>When that transfer was recorded here (UTC); <c>null</c> while the money is still to be sent.</summary>
    public DateTimeOffset? SentAt { get; private set; }

    /// <summary>The user who recorded the transfer.</summary>
    public Guid? SentByUserId { get; private set; }

    /// <summary>Postgres <c>xmin</c>: the second of two changes at once fails instead of overwriting.</summary>
    public uint Version { get; private set; }

    /// <summary>
    /// What <paramref name="payment"/> paid for was cancelled and <paramref name="refund"/> was written for
    /// the money. Only cancelling calls this, on rows it has just read and written, so anything that does not
    /// fit is a bug. A wallet's charge pays for nothing that can be cancelled: its money is given back from
    /// the wallet (§18 <i>Money back</i>).
    /// </summary>
    public static OnlineRefund Owe(OnlinePayment purchase, Payment payment, Payment refund)
    {
        ArgumentNullException.ThrowIfNull(purchase);
        ArgumentNullException.ThrowIfNull(payment);
        ArgumentNullException.ThrowIfNull(refund);

        if (purchase.Status != OnlinePaymentStatus.Paid || !purchase.Wrote(payment))
        {
            throw new InvalidOperationException("This payment did not come by this online payment.");
        }

        if (payment.WalletMemberId is not null || payment.Method != PaymentMethod.Online)
        {
            throw new InvalidOperationException("Only money the gateway took for an item is sent back.");
        }

        if (refund.Kind != PaymentKind.Refund || refund.Method != PaymentMethod.Online || refund.Amount != payment.Amount)
        {
            throw new InvalidOperationException("The refund does not give this payment back.");
        }

        return new OnlineRefund { OnlinePaymentId = purchase.Id, PaymentId = payment.Id, RefundPaymentId = refund.Id };
    }

    /// <summary>
    /// The Owner has sent the money back to the member's card. Recorded once and never changed: the
    /// gym's proof that it paid. The refund itself was counted at the cancel.
    /// </summary>
    public Result RecordSent(string trackingNumber, Guid userId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(trackingNumber);

        if (SentAt is not null)
        {
            return Result.Failure(OnlinePaymentErrors.RefundAlreadySent);
        }

        var clean = trackingNumber.Trim();
        if (clean.Length == 0)
        {
            return Result.Failure(OnlinePaymentErrors.RefundTrackingNumberRequired);
        }

        if (clean.Length > Payment.ReferenceNumberMaxLength)
        {
            return Result.Failure(OnlinePaymentErrors.RefundTrackingNumberTooLong);
        }

        TrackingNumber = clean;
        SentAt = now;
        SentByUserId = userId;

        return Result.Success();
    }
}
