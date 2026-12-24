using Gym.Domain.Common;

namespace Gym.Domain.Payments;

/// <summary>
/// Money moving for a subscription, a service charge or a cafe order (BUSINESS_RULES.md §5).
/// Never edited or deleted: a mistaken entry is fixed with a full refund whose reason explains
/// the mistake.
/// </summary>
/// <remarks>
/// All three targets are now set by something: <see cref="SubscriptionId"/> since task 4.4,
/// <see cref="ServiceChargeId"/> since the cardio charge (5.7) and <see cref="CafeOrderId"/> since
/// cafe orders (7.2). The database's one-target check constraint has been enforced from this
/// table's first row throughout. A "void" (BUSINESS_RULES.md §5) is not a separate code path: it
/// is a full-amount refund whose reason explains the mistake.
/// </remarks>
public sealed class Payment : Entity
{
    /// <summary>The column is <c>numeric(18,2)</c>, matching every other money column.</summary>
    public const int AmountDecimals = 2;

    public const decimal MaxAmount = 9_999_999_999_999_999.99m;

    public const int ReferenceNumberMaxLength = 100;

    public const int ReasonMaxLength = 500;

    // For EF Core.
    private Payment()
    {
    }

    public Guid? SubscriptionId { get; private set; }

    public Guid? CafeOrderId { get; private set; }

    /// <summary>BUSINESS_RULES.md §7 <i>Gym services</i>: the third thing a payment can belong to.</summary>
    public Guid? ServiceChargeId { get; private set; }

    public PaymentKind Kind { get; private set; }

    public decimal Amount { get; private set; }

    public PaymentMethod Method { get; private set; }

    public string? ReferenceNumber { get; private set; }

    /// <summary>A moment (UTC): when the payment was received, not a business date.</summary>
    public DateTimeOffset PaidAt { get; private set; }

    /// <summary>
    /// The staff user who took the money or gave it back. <c>null</c> for exactly one kind of row: a
    /// payment a member made online (BUSINESS_RULES.md §17), which nobody at the desk received. Giving
    /// that money back is a staff user's work and names them.
    /// </summary>
    public Guid? ReceivedByUserId { get; private set; }

    /// <summary>Required for a refund; always null for a payment.</summary>
    public string? Reason { get; private set; }

    /// <summary>
    /// The «تسویه یکجا» this payment was written by (BUSINESS_RULES.md §5 <i>Settling several items
    /// at once</i>): every row of one handover of money carries the same id, so the history can
    /// show them together. <c>null</c> for a payment taken on its own, and always for a refund.
    /// </summary>
    public Guid? SettlementId { get; private set; }

    public static Result<Payment> RegisterForSubscription(
        Guid subscriptionId, decimal amount, PaymentMethod method, string? referenceNumber,
        Guid receivedByUserId, DateTimeOffset paidAt) =>
        Create(Target.Subscription(subscriptionId), PaymentKind.Payment, amount, method, referenceNumber, receivedByUserId, paidAt, reason: null);

    /// <summary>
    /// Money a member paid online for a plan (BUSINESS_RULES.md §17), already verified with the
    /// gateway. The one payment with no receiver, and the one way to write the method
    /// <see cref="PaymentMethod.Online"/>.
    /// </summary>
    /// <param name="referenceNumber">The gateway's reference for the transaction, when it gave one.</param>
    public static Result<Payment> RegisterOnlineForSubscription(
        Guid subscriptionId, decimal amount, string? referenceNumber, DateTimeOffset paidAt) =>
        Create(Target.Subscription(subscriptionId), PaymentKind.Payment, amount, PaymentMethod.Online, referenceNumber, receivedByUserId: null, paidAt, reason: null);

    /// <summary>
    /// A refund, or a "void" when it happens to be the full amount of a mistaken payment
    /// (BUSINESS_RULES.md §5) — the reason is the only thing that tells the two apart, so there is
    /// no separate void factory. Whether it exceeds the subscription's net paid amount is checked
    /// by the caller, which is the only place that knows the running total.
    /// </summary>
    public static Result<Payment> RegisterRefundForSubscription(
        Guid subscriptionId, decimal amount, PaymentMethod method, string? referenceNumber, string reason,
        Guid receivedByUserId, DateTimeOffset paidAt) =>
        CreateRefund(Target.Subscription(subscriptionId), amount, method, referenceNumber, reason, receivedByUserId, paidAt);

    /// <summary>
    /// Money taken for a cafe order (BUSINESS_RULES.md §8), whether at the till or later against
    /// an order left on a member's account. Nothing about this differs from paying for a
    /// subscription: same instalments, same statuses, same debt.
    /// </summary>
    public static Result<Payment> RegisterForCafeOrder(
        Guid cafeOrderId, decimal amount, PaymentMethod method, string? referenceNumber,
        Guid receivedByUserId, DateTimeOffset paidAt) =>
        Create(Target.CafeOrder(cafeOrderId), PaymentKind.Payment, amount, method, referenceNumber, receivedByUserId, paidAt, reason: null);

    /// <summary>
    /// The cafe twin of <see cref="RegisterRefundForSubscription"/>. Cancelling a paid order
    /// writes one of these for whatever was actually paid, so the gym never holds money for
    /// something it has decided is not owed (BUSINESS_RULES.md §5: there is no wallet).
    /// </summary>
    public static Result<Payment> RegisterRefundForCafeOrder(
        Guid cafeOrderId, decimal amount, PaymentMethod method, string? referenceNumber, string reason,
        Guid receivedByUserId, DateTimeOffset paidAt) =>
        CreateRefund(Target.CafeOrder(cafeOrderId), amount, method, referenceNumber, reason, receivedByUserId, paidAt);

    public static Result<Payment> RegisterForServiceCharge(
        Guid serviceChargeId, decimal amount, PaymentMethod method, string? referenceNumber,
        Guid receivedByUserId, DateTimeOffset paidAt) =>
        Create(Target.ServiceCharge(serviceChargeId), PaymentKind.Payment, amount, method, referenceNumber, receivedByUserId, paidAt, reason: null);

    /// <summary>
    /// The service-charge twin of <see cref="RegisterRefundForSubscription"/>. Voiding a charge
    /// that has been paid writes one of these for the whole net paid amount, so the gym never
    /// holds money for something it has decided is not owed (BUSINESS_RULES.md §5: there is no
    /// wallet and no credit balance).
    /// </summary>
    public static Result<Payment> RegisterRefundForServiceCharge(
        Guid serviceChargeId, decimal amount, PaymentMethod method, string? referenceNumber, string reason,
        Guid receivedByUserId, DateTimeOffset paidAt) =>
        CreateRefund(Target.ServiceCharge(serviceChargeId), amount, method, referenceNumber, reason, receivedByUserId, paidAt);

    /// <summary>
    /// Marks this payment as one row of a «تسویه یکجا». Called by the settle handlers right after
    /// registering each row, never on input from the desk, so misuse is a bug and throws instead
    /// of returning a <see cref="Result"/>. A refund is never part of a settlement: correcting one
    /// refunds each row on its own (§5).
    /// </summary>
    public void JoinSettlement(Guid settlementId)
    {
        if (settlementId == Guid.Empty)
        {
            throw new ArgumentException("A settlement id cannot be empty.", nameof(settlementId));
        }

        if (Kind != PaymentKind.Payment)
        {
            throw new InvalidOperationException("A refund cannot be part of a settlement.");
        }

        if (SettlementId is not null)
        {
            throw new InvalidOperationException("This payment is already part of a settlement.");
        }

        SettlementId = settlementId;
    }

    /// <summary>
    /// Also used by <c>PaymentRules</c>, so the form hears the same answer as the entity
    /// (the same split <see cref="Domain.Pricing.PriceList.CheckPrice"/> uses for a price).
    /// </summary>
    public static Error? CheckAmount(decimal amount)
    {
        if (amount <= 0)
        {
            return PaymentErrors.AmountNotPositive;
        }

        if (amount > MaxAmount)
        {
            return PaymentErrors.AmountTooLarge;
        }

        return decimal.Round(amount, AmountDecimals) != amount ? PaymentErrors.AmountTooManyDecimals : null;
    }

    private static Result<Payment> CreateRefund(
        Target target, decimal amount, PaymentMethod method, string? referenceNumber, string reason,
        Guid receivedByUserId, DateTimeOffset paidAt)
    {
        ArgumentNullException.ThrowIfNull(reason);

        var cleanReason = reason.Trim();
        if (cleanReason.Length == 0)
        {
            return Result.Failure<Payment>(PaymentErrors.RefundReasonRequired);
        }

        if (cleanReason.Length > ReasonMaxLength)
        {
            return Result.Failure<Payment>(PaymentErrors.RefundReasonTooLong);
        }

        return Create(target, PaymentKind.Refund, amount, method, referenceNumber, receivedByUserId, paidAt, cleanReason);
    }

    private static Result<Payment> Create(
        Target target, PaymentKind kind, decimal amount, PaymentMethod method, string? referenceNumber,
        Guid? receivedByUserId, DateTimeOffset paidAt, string? reason)
    {
        // §17: the desk never takes money «از درگاه»; only the gateway's verified payment is written so.
        if (kind == PaymentKind.Payment && method == PaymentMethod.Online && receivedByUserId is not null)
        {
            return Result.Failure<Payment>(PaymentErrors.MethodInvalid);
        }

        var amountError = CheckAmount(amount);
        if (amountError is not null)
        {
            return Result.Failure<Payment>(amountError);
        }

        var cleanReference = referenceNumber?.Trim();
        if (cleanReference is { Length: 0 })
        {
            cleanReference = null;
        }

        if (cleanReference is not null && cleanReference.Length > ReferenceNumberMaxLength)
        {
            return Result.Failure<Payment>(PaymentErrors.ReferenceNumberTooLong);
        }

        return new Payment
        {
            SubscriptionId = target.SubscriptionId,
            ServiceChargeId = target.ServiceChargeId,
            CafeOrderId = target.CafeOrderId,
            Kind = kind,
            Amount = amount,
            Method = method,
            ReferenceNumber = cleanReference,
            PaidAt = paidAt,
            ReceivedByUserId = receivedByUserId,
            Reason = reason,
        };
    }

    /// <summary>
    /// The one thing this payment belongs to (BUSINESS_RULES.md §5), so the rule is in the type
    /// system rather than in a comment above three nullable parameters. The check constraint in
    /// the database says the same thing about the row.
    /// </summary>
    private readonly record struct Target(Guid? SubscriptionId, Guid? ServiceChargeId, Guid? CafeOrderId)
    {
        public static Target Subscription(Guid id) => new(id, null, null);

        public static Target ServiceCharge(Guid id) => new(null, id, null);

        public static Target CafeOrder(Guid id) => new(null, null, id);
    }
}
