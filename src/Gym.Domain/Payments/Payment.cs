using Gym.Domain.Common;

namespace Gym.Domain.Payments;

/// <summary>
/// Money moving for a subscription, a service charge or a cafe order (BUSINESS_RULES.md §5), or in
/// and out of a member's wallet (§18). Never edited or deleted: a mistaken entry is undone by a row of
/// its own, whose reason explains the mistake.
/// </summary>
/// <remarks>
/// <para>
/// All three targets are now set by something: <see cref="SubscriptionId"/> since task 4.4,
/// <see cref="ServiceChargeId"/> since the cardio charge (5.7) and <see cref="CafeOrderId"/> since
/// cafe orders (7.2). The database's one-target check constraint has been enforced from this
/// table's first row throughout.
/// </para>
/// <para>
/// A wallet is not a record of its own (ADR 0013): it is the rows here that carry its member in
/// <see cref="WalletMemberId"/>. A charge and its giving back are on no item; paying from it is an
/// ordinary payment on an item with the method <see cref="PaymentMethod.Wallet"/>. The factories ask
/// for that member every time, <c>null</c> for other money, so no caller can forget it unnoticed.
/// </para>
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

    /// <summary>
    /// The member whose wallet this row moves (BUSINESS_RULES.md §18): set on a charge and a giving
    /// back, which are on no item, and on whatever is paid from the wallet or returned to it.
    /// <c>null</c> for all other money.
    /// </summary>
    public Guid? WalletMemberId { get; private set; }

    /// <summary>
    /// The key the desk's form sent with a wallet's charge or giving back (BUSINESS_RULES.md §18): the
    /// same request sent twice, because its answer was lost, carries the same key and is written once.
    /// A charge paid online has the id of its <see cref="OnlinePayment"/> here. <c>null</c> for all other
    /// money.
    /// </summary>
    public Guid? WalletRequestId { get; private set; }

    public PaymentKind Kind { get; private set; }

    public decimal Amount { get; private set; }

    public PaymentMethod Method { get; private set; }

    public string? ReferenceNumber { get; private set; }

    /// <summary>A moment (UTC): when the payment was received, not a business date.</summary>
    public DateTimeOffset PaidAt { get; private set; }

    /// <summary>
    /// The staff user who took the money or gave it back. <c>null</c> for what a member paid by
    /// themselves, which nobody at the desk received: at the bank (BUSINESS_RULES.md §17), a plan or a debt
    /// from their wallet in the app, or a debt their online charge paid at once (§18). Giving that money
    /// back is a staff user's work and names them.
    /// </summary>
    public Guid? ReceivedByUserId { get; private set; }

    /// <summary>Required for a refund; always null for a payment.</summary>
    public string? Reason { get; private set; }

    /// <summary>
    /// How the money this row puts on a wallet had come to the gym, when what it paid for was cancelled
    /// (BUSINESS_RULES.md §18 <i>What is cancelled goes to the wallet first</i>). It moves from the item to
    /// the wallet without leaving the drawer or the account, so it is no money received or given back, and
    /// the way it came decides how it may leave. <c>null</c> on every other row, also when the money had
    /// come from the wallet itself.
    /// </summary>
    public PaymentMethod? ArrivedBy { get; private set; }

    /// <summary>
    /// The payment this refund undoes because its money never came («این پول دریافت نشده بود», §18). One
    /// payment is undone once. <c>null</c> on every other row.
    /// </summary>
    public Guid? UndoesPaymentId { get; private set; }

    /// <summary>
    /// The «تسویه یکجا» this payment was written by (BUSINESS_RULES.md §5 <i>Settling several items
    /// at once</i>): every row of one handover of money carries the same id, so the history can
    /// show them together. The debts a wallet's charge paid at once (§18) carry the charge's own id, and
    /// those a member paid at the gateway (§17) their <see cref="OnlinePayment"/>'s, also when it was one.
    /// <c>null</c> for a payment taken on its own, and always for a refund.
    /// </summary>
    public Guid? SettlementId { get; private set; }

    public static Result<Payment> RegisterForSubscription(
        Guid subscriptionId, decimal amount, PaymentMethod method, string? referenceNumber,
        Guid receivedByUserId, DateTimeOffset paidAt, Guid? walletMemberId) =>
        Create(Target.Subscription(subscriptionId, walletMemberId), PaymentKind.Payment, amount, method, referenceNumber, receivedByUserId, paidAt, reason: null);

    /// <summary>
    /// Money a member paid online for a plan (BUSINESS_RULES.md §17), already verified with the
    /// gateway. It has no receiver, as all money paid with the method <see cref="PaymentMethod.Online"/>.
    /// </summary>
    /// <param name="referenceNumber">The gateway's reference for the transaction, when it gave one.</param>
    public static Result<Payment> RegisterOnlineForSubscription(
        Guid subscriptionId, decimal amount, string? referenceNumber, DateTimeOffset paidAt) =>
        Create(Target.Subscription(subscriptionId, walletMemberId: null), PaymentKind.Payment, amount, PaymentMethod.Online, referenceNumber, receivedByUserId: null, paidAt, reason: null);

    /// <summary>
    /// A plan a member bought in the app from their own wallet (BUSINESS_RULES.md §18 <i>Paying from
    /// it</i>). At the desk the same payment is <see cref="RegisterForSubscription"/> and names who
    /// entered it; here nobody did, so it has no receiver. Whether the balance covers it is checked by
    /// the caller, under the member's lock.
    /// </summary>
    public static Result<Payment> RegisterFromWalletInApp(
        Guid subscriptionId, decimal amount, DateTimeOffset paidAt, Guid walletMemberId) =>
        Create(Target.Subscription(subscriptionId, walletMemberId), PaymentKind.Payment, amount, PaymentMethod.Wallet, referenceNumber: null, receivedByUserId: null, paidAt, reason: null);

    /// <summary>
    /// What a member paid online of a debt (BUSINESS_RULES.md §17 <i>Paying a debt</i>), already verified with
    /// the gateway: one row per item they ticked, tied together by the attempt they came from.
    /// </summary>
    public static Result<Payment> RegisterOnlineForDebt(
        PaymentTargetKind kind, Guid itemId, decimal amount, string? referenceNumber, DateTimeOffset paidAt, Guid onlinePaymentId) =>
        CreateDebtPaidInApp(Target.Item(kind, itemId, walletMemberId: null), amount, PaymentMethod.Online, referenceNumber, paidAt, onlinePaymentId);

    /// <summary>
    /// The same paid from the member's own wallet in the app, with no bank and nobody at the desk
    /// (BUSINESS_RULES.md §18 <i>Paying from it</i>). Whether the balance covers it is checked by the caller,
    /// under the member's lock.
    /// </summary>
    /// <param name="settlementId">Shared by everything paid in this one go.</param>
    public static Result<Payment> RegisterFromWalletForDebt(
        PaymentTargetKind kind, Guid itemId, decimal amount, DateTimeOffset paidAt, Guid walletMemberId, Guid settlementId) =>
        CreateDebtPaidInApp(Target.Item(kind, itemId, walletMemberId), amount, PaymentMethod.Wallet, referenceNumber: null, paidAt, settlementId);

    /// <summary>
    /// Puts what was paid for a cancelled or voided item on its member's wallet (BUSINESS_RULES.md §18
    /// <i>What is cancelled goes to the wallet first</i>). How much is still paid on the item is known to
    /// the caller only, under the member's lock.
    /// </summary>
    /// <param name="paidBy">
    /// How the money had been paid: from the wallet, which gets its own back, or any other way
    /// (<see cref="ArrivedBy"/>).
    /// </param>
    public static Result<Payment> ReturnToWallet(
        PaymentTargetKind kind, Guid itemId, decimal amount, PaymentMethod paidBy, string reason,
        Guid userId, DateTimeOffset now, Guid walletMemberId)
    {
        var returned = CreateRefund(
            Target.Item(kind, itemId, walletMemberId), amount, PaymentMethod.Wallet, referenceNumber: null, reason, userId, now);
        if (returned.IsSuccess && paidBy != PaymentMethod.Wallet)
        {
            returned.Value.ArrivedBy = paidBy;
        }

        return returned;
    }

    /// <summary>
    /// Gives the money of a cancelled or voided item back the way it came: a guest's and a walk-in's, who
    /// have no wallet, and that of فروشگاه, آنالیز and متفرقه, which is someone else's (§18). Neither can be
    /// paid from a wallet or at the gateway, so those two are no way back.
    /// </summary>
    public static Result<Payment> GiveBack(
        PaymentTargetKind kind, Guid itemId, decimal amount, PaymentMethod method, string reason,
        Guid userId, DateTimeOffset now) =>
        IsDeskMethod(method)
            ? CreateRefund(Target.Item(kind, itemId, walletMemberId: null), amount, method, referenceNumber: null, reason, userId, now)
            : Result.Failure<Payment>(PaymentErrors.MethodInvalid);

    /// <summary>
    /// Money taken for a cafe order (BUSINESS_RULES.md §8), whether at the till or later against
    /// an order left on a member's account. Nothing about this differs from paying for a
    /// subscription: same instalments, same statuses, same debt.
    /// </summary>
    public static Result<Payment> RegisterForCafeOrder(
        Guid cafeOrderId, decimal amount, PaymentMethod method, string? referenceNumber,
        Guid receivedByUserId, DateTimeOffset paidAt, Guid? walletMemberId) =>
        Create(Target.CafeOrder(cafeOrderId, walletMemberId), PaymentKind.Payment, amount, method, referenceNumber, receivedByUserId, paidAt, reason: null);

    public static Result<Payment> RegisterForServiceCharge(
        Guid serviceChargeId, decimal amount, PaymentMethod method, string? referenceNumber,
        Guid receivedByUserId, DateTimeOffset paidAt, Guid? walletMemberId) =>
        Create(Target.ServiceCharge(serviceChargeId, walletMemberId), PaymentKind.Payment, amount, method, referenceNumber, receivedByUserId, paidAt, reason: null);

    /// <summary>
    /// Money put on a member's wallet (شارژ, BUSINESS_RULES.md §18). It arrives like any payment, by
    /// cash, card or transfer, and is on no item yet; from the wallet itself it cannot come.
    /// </summary>
    /// <param name="requestId">See <see cref="WalletRequestId"/>.</param>
    public static Result<Payment> RegisterWalletCharge(
        Guid memberId, decimal amount, PaymentMethod method, string? referenceNumber,
        Guid receivedByUserId, DateTimeOffset paidAt, Guid requestId) =>
        method == PaymentMethod.Wallet
            ? Result.Failure<Payment>(PaymentErrors.MethodInvalid)
            : Create(Target.Wallet(memberId, requestId), PaymentKind.Payment, amount, method, referenceNumber, receivedByUserId, paidAt, reason: null);

    /// <summary>
    /// Money a member put on their own wallet through the gateway (§18 <i>Charging it</i>), already
    /// verified. No receiver, as every payment made online.
    /// </summary>
    /// <param name="onlinePaymentId">
    /// The attempt it came from, kept as the row's <see cref="WalletRequestId"/>: the database then
    /// refuses to write the same money twice, whatever the code does.
    /// </param>
    public static Result<Payment> RegisterOnlineWalletCharge(
        Guid memberId, decimal amount, string? referenceNumber, DateTimeOffset paidAt, Guid onlinePaymentId) =>
        Create(Target.Wallet(memberId, onlinePaymentId), PaymentKind.Payment, amount, PaymentMethod.Online, referenceNumber, receivedByUserId: null, paidAt, reason: null);

    /// <summary>
    /// Money of a wallet given back to its member (پس دادن موجودی, §18): a refund on no item, with
    /// its reason. Whether the balance covers it is checked by the caller, which is the only place
    /// that knows the balance. The gateway gives nothing back by itself, so «درگاه» is not a way out (§17).
    /// </summary>
    /// <param name="requestId">See <see cref="WalletRequestId"/>.</param>
    public static Result<Payment> RegisterWalletWithdrawal(
        Guid memberId, decimal amount, PaymentMethod method, string? referenceNumber, string reason,
        Guid receivedByUserId, DateTimeOffset paidAt, Guid requestId) =>
        IsDeskMethod(method)
            ? CreateRefund(Target.Wallet(memberId, requestId), amount, method, referenceNumber, reason, receivedByUserId, paidAt)
            : Result.Failure<Payment>(PaymentErrors.MethodInvalid);

    /// <summary>
    /// Whether this is money the desk said it took for an item, which is all that can turn out never to have
    /// come (BUSINESS_RULES.md §18): the bank has confirmed a payment at the gateway, and one from the wallet
    /// came off a real balance. A charge entered by mistake is given back from the wallet instead.
    /// </summary>
    public bool WasTakenAtTheDesk =>
        Kind == PaymentKind.Payment && IsDeskMethod(Method) && WalletMemberId is null;

    /// <summary>
    /// Undoes this payment because its money never came («این پول دریافت نشده بود», §18): a refund of all of
    /// it by its own method, which takes it off the money received and leaves the item owed again. Whether it
    /// still stands is known to the caller only.
    /// </summary>
    public Result<Payment> Undo(string reason, Guid userId, DateTimeOffset now)
    {
        if (!WasTakenAtTheDesk)
        {
            return Result.Failure<Payment>(PaymentErrors.CannotBeUndone);
        }

        var undone = CreateRefund(
            new Target(SubscriptionId, ServiceChargeId, CafeOrderId, WalletMemberId: null), Amount, Method,
            referenceNumber: null, reason, userId, now);
        if (undone.IsSuccess)
        {
            undone.Value.UndoesPaymentId = Id;
        }

        return undone;
    }

    /// <summary>
    /// What this charge pays of a debt its member already had (BUSINESS_RULES.md §18 <i>By itself</i>):
    /// an ordinary payment from the wallet, entered by whoever took the charge. Called on the charge
    /// just written, never on input, so misuse is a bug and throws.
    /// </summary>
    /// <remarks>
    /// It is dated a moment after the charge: the wallet's rows are read in order, and the money cannot
    /// leave before it came. It carries the charge's id as its <see cref="SettlementId"/>, so what one
    /// charge paid is known without a column of its own.
    /// </remarks>
    public Payment PayDebt(PaymentTargetKind kind, Guid itemId, decimal amount)
    {
        if (WalletMemberId is not { } memberId || WalletRules.MovementOf(Kind, Method) != WalletMovementKind.Charge)
        {
            throw new InvalidOperationException("Only a wallet's charge pays its member's debts.");
        }

        var paid = Create(
            Target.Item(kind, itemId, memberId), PaymentKind.Payment, amount, PaymentMethod.Wallet, referenceNumber: null, ReceivedByUserId,
            PaidAt.AddMicroseconds(1), reason: null);
        if (paid.IsFailure)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), amount, paid.Error.Description);
        }

        paid.Value.JoinSettlement(Id);

        return paid.Value;
    }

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

        if (SubscriptionId is null && ServiceChargeId is null && CafeOrderId is null)
        {
            throw new InvalidOperationException("A wallet's charge settles no item.");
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

    /// <summary>The three ways money itself comes to the desk and leaves it.</summary>
    private static bool IsDeskMethod(PaymentMethod method) =>
        method is PaymentMethod.Cash or PaymentMethod.Card or PaymentMethod.BankTransfer;

    /// <summary>
    /// Always one of a settlement, also when it is the only one: that is what tells a debt paid in the app
    /// from a plan bought there (§17 <i>In the panel</i>).
    /// </summary>
    private static Result<Payment> CreateDebtPaidInApp(
        Target target, decimal amount, PaymentMethod method, string? referenceNumber, DateTimeOffset paidAt, Guid settlementId)
    {
        var paid = Create(target, PaymentKind.Payment, amount, method, referenceNumber, receivedByUserId: null, paidAt, reason: null);
        if (paid.IsSuccess)
        {
            paid.Value.JoinSettlement(settlementId);
        }

        return paid;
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

        // An item paid from a wallet names the wallet, and one paid any other way names none. The
        // caller decides both together, so a mismatch is a bug, not something a user can cause.
        if (!target.IsWallet && (method == PaymentMethod.Wallet) != (target.WalletMemberId is not null))
        {
            throw new ArgumentException("The wallet's member goes with the method Wallet, and only with it.", nameof(target));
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
            WalletMemberId = target.WalletMemberId,
            WalletRequestId = target.WalletRequestId,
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
    /// system rather than in a comment above three nullable parameters: one item, with the wallet
    /// it was paid from if any, or a wallet and no item (§18). The check constraint in the database
    /// says the same thing about the row.
    /// </summary>
    private readonly record struct Target(
        Guid? SubscriptionId, Guid? ServiceChargeId, Guid? CafeOrderId, Guid? WalletMemberId, Guid? WalletRequestId = null)
    {
        /// <summary>On no item: the wallet itself is charged or given back.</summary>
        public bool IsWallet => SubscriptionId is null && ServiceChargeId is null && CafeOrderId is null;

        public static Target Subscription(Guid id, Guid? walletMemberId) => new(id, null, null, walletMemberId);

        public static Target ServiceCharge(Guid id, Guid? walletMemberId) => new(null, id, null, walletMemberId);

        public static Target CafeOrder(Guid id, Guid? walletMemberId) => new(null, null, id, walletMemberId);

        public static Target Item(PaymentTargetKind kind, Guid id, Guid? walletMemberId) => kind switch
        {
            PaymentTargetKind.Subscription => Subscription(id, walletMemberId),
            PaymentTargetKind.ServiceCharge => ServiceCharge(id, walletMemberId),
            PaymentTargetKind.CafeOrder => CafeOrder(id, walletMemberId),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "A payment is for an item."),
        };

        public static Target Wallet(Guid memberId, Guid requestId) =>
            requestId == Guid.Empty
                ? throw new ArgumentException("A wallet's request id cannot be empty.", nameof(requestId))
                : new(null, null, null, memberId, requestId);
    }
}
