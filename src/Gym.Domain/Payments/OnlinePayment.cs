using Gym.Domain.Common;
using Gym.Domain.Discounts;
using Gym.Domain.Subscriptions;

namespace Gym.Domain.Payments;

/// <summary>
/// One attempt by a member to pay online for a plan of their own (BUSINESS_RULES.md §17, ADR 0012), or
/// to put money on their wallet (§18, ADR 0013): what it is for, the amount fixed as it started, and
/// what became of it.
/// </summary>
/// <remarks>
/// <para>
/// <b>Not money.</b> The money is the <see cref="Payment"/> this leads to, written only once the
/// gateway has verified it, together with the plan. An attempt that comes to nothing leaves no plan,
/// no money on the wallet and no debt, only this row.
/// </para>
/// <para>
/// <b>Money that came is always recorded.</b> <see cref="MarkPaid"/> therefore refuses only a second
/// time: neither <see cref="OnlinePaymentStatus.Failed"/> nor <see cref="OnlinePaymentStatus.NotAccepted"/>
/// stands in its way, because the gateway, not this row, knows whether money moved.
/// </para>
/// <para>
/// <b>One of two things.</b> A plan has its sessions and their price; a wallet's charge has neither,
/// because the amount is all there is to it (<see cref="IsWalletCharge"/>). The shop's orders will use
/// the same row (roadmap 16.6), with a target of their own beside these.
/// </para>
/// </remarks>
public sealed class OnlinePayment : Entity
{
    /// <summary>The least and the most the gateway takes in one payment, in Toman (Zarinpal's limits).</summary>
    public const decimal MinAmount = 1_000m;

    public const decimal MaxAmount = 100_000_000m;

    /// <summary>
    /// With this many plans waiting to start, a member buys no other online (§17 <i>What is sold, to
    /// whom</i>): plans are bought at today's price, so without a limit a year of them could be.
    /// </summary>
    public const int MaxWaitingPlans = 3;

    /// <summary>Zarinpal's authority has 36 characters.</summary>
    public const int AuthorityMaxLength = 50;

    /// <summary>A card number with its middle hidden, as the gateway gives it: «502229******5995».</summary>
    public const int CardNumberMaxLength = 20;

    /// <summary>Rials are the gateway's smallest unit, a tenth of a Toman.</summary>
    private const int RialsPerToman = 10;

    // For EF Core.
    private OnlinePayment()
    {
    }

    public Guid MemberId { get; private set; }

    /// <summary>The plan's sessions; its days follow from them (§3). <c>null</c> for a wallet's charge.</summary>
    public int? SessionCount { get; private set; }

    /// <summary>
    /// The price of one session as the payment started: a price changed meanwhile does not reach it
    /// (§17). <c>null</c> for a wallet's charge.
    /// </summary>
    public decimal? SessionPrice { get; private set; }

    /// <summary>What a discount code took off the plan's price, fixed as the payment started; 0 without one (§3).</summary>
    public decimal DiscountAmount { get; private set; }

    /// <summary>The code it came from; set exactly when something was taken off.</summary>
    public Guid? DiscountCodeId { get; private set; }

    /// <summary>What the member pays, in Toman: the plan's whole price less the discount, or what goes on the wallet.</summary>
    public decimal Amount { get; private set; }

    /// <summary>
    /// Whether it puts money on the member's wallet (§18 <i>Charging it</i>) rather than buying a plan.
    /// The database cannot read this; a query asks for an empty <see cref="SessionCount"/>.
    /// </summary>
    public bool IsWalletCharge => SessionCount is null;

    public OnlinePaymentStatus Status { get; private set; }

    /// <summary>A moment (UTC).</summary>
    public DateTimeOffset StartedAt { get; private set; }

    /// <summary>
    /// The gateway's name for this attempt, unique. <c>null</c> only when it could not be started: a
    /// member is sent to the bank with it, so without one nothing can have been paid.
    /// </summary>
    public string? Authority { get; private set; }

    /// <summary>
    /// When the gym said yes to the money the member had paid (UTC), just before asking the gateway to
    /// verify it. From then on the money may be the gym's, whatever is heard back, so the attempt is
    /// not closed for want of an answer (<see cref="Accept"/>).
    /// </summary>
    public DateTimeOffset? AcceptedAt { get; private set; }

    /// <summary>
    /// The bank's reference for the money, once verified. Not unique in the database on purpose: a
    /// number the bank gave twice must never stop the gym from recording money it has received.
    /// </summary>
    public string? ReferenceNumber { get; private set; }

    /// <summary>The card it was paid with, its middle hidden: where a refund goes back to (§17).</summary>
    public string? CardNumber { get; private set; }

    /// <summary>The <see cref="Payment"/> written for it; set exactly when <see cref="OnlinePaymentStatus.Paid"/>.</summary>
    public Guid? PaymentId { get; private set; }

    /// <summary>When its outcome was last decided (UTC); <c>null</c> while <see cref="OnlinePaymentStatus.Open"/>.</summary>
    public DateTimeOffset? SettledAt { get; private set; }

    /// <summary>
    /// The refund written when its plan was cancelled; <c>null</c> while the plan stands. The money
    /// itself still has to be sent to the member's card (<see cref="RecordRefundSent"/>).
    /// </summary>
    public Guid? RefundPaymentId { get; private set; }

    /// <summary>The bank's tracking number of the transfer that gave the money back (§17).</summary>
    public string? RefundTrackingNumber { get; private set; }

    /// <summary>When that transfer was recorded here (UTC); <c>null</c> while the money is still to be sent.</summary>
    public DateTimeOffset? RefundSentAt { get; private set; }

    /// <summary>The user who recorded the transfer.</summary>
    public Guid? RefundSentByUserId { get; private set; }

    /// <summary>Postgres <c>xmin</c>: the second of two changes at once fails instead of overwriting.</summary>
    public uint Version { get; private set; }

    /// <summary>
    /// A member starts to buy a plan of <paramref name="sessionCount"/> sessions at today's session
    /// price. Whether this member may buy is the caller's to check: it takes their other plans.
    /// </summary>
    public static Result<OnlinePayment> StartPlan(
        Guid memberId, int sessionCount, decimal sessionPrice, DateTimeOffset startedAt, AppliedDiscount? discount = null)
    {
        var days = Subscription.DurationDaysFor(sessionCount);
        if (days.IsFailure)
        {
            return Result.Failure<OnlinePayment>(days.Error);
        }

        return Start(memberId, sessionCount, sessionPrice, sessionCount * sessionPrice - (discount?.Amount ?? 0m), startedAt, discount);
    }

    /// <summary>
    /// A member starts to put <paramref name="amount"/> on their own wallet (BUSINESS_RULES.md §18).
    /// Whether the gym takes such a charge now is the caller's to check: it takes the Owner's settings
    /// and what the wallet holds.
    /// </summary>
    public static Result<OnlinePayment> StartWalletCharge(Guid memberId, decimal amount, DateTimeOffset startedAt) =>
        Start(memberId, sessionCount: null, sessionPrice: null, amount, startedAt, discount: null);

    private static Result<OnlinePayment> Start(
        Guid memberId, int? sessionCount, decimal? sessionPrice, decimal amount, DateTimeOffset startedAt, AppliedDiscount? discount) =>
        amount is < MinAmount or > MaxAmount || amount * RialsPerToman % 1 != 0
            ? Result.Failure<OnlinePayment>(OnlinePaymentErrors.AmountNotPayable)
            : new OnlinePayment
            {
                MemberId = memberId,
                SessionCount = sessionCount,
                SessionPrice = sessionPrice,
                DiscountAmount = discount?.Amount ?? 0m,
                DiscountCodeId = discount?.CodeId,
                Amount = amount,
                Status = OnlinePaymentStatus.Open,
                StartedAt = startedAt,
            };

    /// <summary>What its plan is sold with; <c>null</c> without a code.</summary>
    public AppliedDiscount? Discount => DiscountCodeId is { } codeId ? new AppliedDiscount(codeId, DiscountAmount) : null;

    /// <summary>The gateway accepted it: from now on the member can pay, under this name.</summary>
    public void SendToBank(string authority)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(authority);

        if (Authority is not null || Status != OnlinePaymentStatus.Open)
        {
            throw new InvalidOperationException("This online payment was already sent to the bank or closed.");
        }

        Authority = authority;
    }

    /// <summary>
    /// The member has paid and the gym takes the money: the gateway is about to be asked to verify
    /// the money. Written first, so an answer that never arrives is not mistaken for no money. A
    /// failed attempt paid on a second try opens again.
    /// </summary>
    public void Accept(DateTimeOffset now)
    {
        if (Status is OnlinePaymentStatus.Paid or OnlinePaymentStatus.NotAccepted)
        {
            throw new InvalidOperationException("This online payment has already been decided.");
        }

        Status = OnlinePaymentStatus.Open;
        SettledAt = null;
        AcceptedAt ??= now;
    }

    /// <summary>No money came. Says nothing new about one that is settled already.</summary>
    public void MarkFailed(DateTimeOffset now)
    {
        if (Status == OnlinePaymentStatus.Open)
        {
            AcceptedAt = null;
            Close(OnlinePaymentStatus.Failed, now);
        }
    }

    /// <summary>
    /// The member paid and the plan can no longer be sold, so the payment is not verified (§17). Says
    /// nothing new about one already paid or accepted, which another request may have done meanwhile.
    /// </summary>
    public void MarkNotAccepted(DateTimeOffset now)
    {
        if (Status != OnlinePaymentStatus.Paid && AcceptedAt is null)
        {
            Close(OnlinePaymentStatus.NotAccepted, now);
        }
    }

    /// <summary>
    /// The gateway verified the money and <paramref name="paymentId"/> was written for it. Once only:
    /// the caller looks first, under the member's lock, so a second call is a bug.
    /// </summary>
    public void MarkPaid(Guid paymentId, string? referenceNumber, string? cardNumber, DateTimeOffset now)
    {
        if (Status == OnlinePaymentStatus.Paid)
        {
            throw new InvalidOperationException("This online payment has already been recorded.");
        }

        PaymentId = paymentId;
        ReferenceNumber = referenceNumber;
        CardNumber = cardNumber;
        AcceptedAt ??= now;
        Close(OnlinePaymentStatus.Paid, now);
    }

    /// <summary>
    /// Its plan was cancelled and <paramref name="refundPaymentId"/> was written for the money (§17
    /// <i>Cancelling and giving the money back</i>). Only cancelling calls this, once: a cancelled
    /// plan cannot be cancelled again, so anything else is a bug. A wallet's charge has no plan to
    /// cancel: its money is given back from the wallet (§18 <i>Money back</i>).
    /// </summary>
    public void OweRefund(Guid refundPaymentId)
    {
        if (refundPaymentId == Guid.Empty)
        {
            throw new ArgumentException("A refund's id cannot be empty.", nameof(refundPaymentId));
        }

        if (IsWalletCharge || Status != OnlinePaymentStatus.Paid || RefundPaymentId is not null)
        {
            throw new InvalidOperationException("This online payment has no money to give back.");
        }

        RefundPaymentId = refundPaymentId;
    }

    /// <summary>
    /// The Owner has sent the money back to the member's card. Recorded once and never changed: the
    /// gym's proof that it paid. The refund itself was counted when the plan was cancelled.
    /// </summary>
    public Result RecordRefundSent(string trackingNumber, Guid userId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(trackingNumber);

        if (RefundPaymentId is null)
        {
            return Result.Failure(OnlinePaymentErrors.NoRefundOwed);
        }

        if (RefundSentAt is not null)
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

        RefundTrackingNumber = clean;
        RefundSentAt = now;
        RefundSentByUserId = userId;

        return Result.Success();
    }

    private void Close(OnlinePaymentStatus outcome, DateTimeOffset now)
    {
        Status = outcome;
        SettledAt = now;
    }
}
