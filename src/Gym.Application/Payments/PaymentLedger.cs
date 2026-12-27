using Gym.Application.Common;
using Gym.Domain.Payments;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Payments;

/// <summary>
/// BUSINESS_RULES.md §4 "net paid = payments − refunds", in one place so every feature that
/// needs it — a subscription's payment status, a service charge's, the member's debt — computes
/// it the same way.
/// </summary>
/// <remarks>
/// One method per target rather than one taking a nullable pair, because a payment belongs to
/// exactly one thing (§5) and the caller always knows which.
/// </remarks>
public static class PaymentLedger
{
    public static Task<decimal> GetNetPaidAsync(IAppDbContext db, Guid subscriptionId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);

        return db.Payments
            .Where(payment => payment.SubscriptionId == subscriptionId)
            .SumAsync(payment => payment.Kind == PaymentKind.Payment ? payment.Amount : -payment.Amount, cancellationToken);
    }

    /// <summary>
    /// A subscription's net paid together with how much of it came by the gateway, in one query: what a
    /// <c>SubscriptionResponse</c> says about its money.
    /// </summary>
    public static async Task<ItemMoney> GetSubscriptionMoneyAsync(
        IAppDbContext db, Guid subscriptionId, CancellationToken cancellationToken)
    {
        var byId = await GetMoneyForSubscriptionsAsync(db, [subscriptionId], cancellationToken);

        return byId.GetValueOrDefault(subscriptionId) ?? ItemMoney.None;
    }

    /// <summary>
    /// The same for several subscriptions in one query, keyed by subscription. One with no payments
    /// at all is missing from the result, so callers read it with <see cref="ItemMoney.None"/>. So are
    /// its cafe and service twins below.
    /// </summary>
    public static Task<Dictionary<Guid, ItemMoney>> GetMoneyForSubscriptionsAsync(
        IAppDbContext db, IReadOnlyCollection<Guid> subscriptionIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);

        return MoneyByItemAsync(
            db.Payments
                .Where(payment => payment.SubscriptionId != null && subscriptionIds.Contains(payment.SubscriptionId.Value))
                .GroupBy(payment => payment.SubscriptionId!.Value),
            cancellationToken);
    }

    /// <summary>
    /// What was paid in one go of a member's debts (§5): by a charge of their wallet, which gives its own id
    /// (§18 <i>By itself</i>), or at the gateway (§17 <i>Paying a debt</i>).
    /// </summary>
    public static Task<decimal> GetSettledByAsync(IAppDbContext db, Guid settlementId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);

        return db.Payments
            .Where(payment => payment.SettlementId == settlementId)
            .SumAsync(payment => payment.Amount, cancellationToken);
    }

    public static Task<decimal> GetNetPaidForCafeOrderAsync(
        IAppDbContext db, Guid cafeOrderId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);

        return db.Payments
            .Where(payment => payment.CafeOrderId == cafeOrderId)
            .SumAsync(payment => payment.Kind == PaymentKind.Payment ? payment.Amount : -payment.Amount, cancellationToken);
    }

    public static Task<decimal> GetNetPaidForServiceChargeAsync(
        IAppDbContext db, Guid serviceChargeId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);

        return db.Payments
            .Where(payment => payment.ServiceChargeId == serviceChargeId)
            .SumAsync(payment => payment.Kind == PaymentKind.Payment ? payment.Amount : -payment.Amount, cancellationToken);
    }

    /// <summary>
    /// Net paid per payment method, only the methods still in credit: what voiding a charge gives
    /// back, one refund per row (BUSINESS_RULES.md §7). Money «از درگاه» is one row per payment.
    /// </summary>
    public static Task<IReadOnlyList<MethodNetPaid>> GetNetPaidByMethodForServiceChargeAsync(
        IAppDbContext db, Guid serviceChargeId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);

        return NetPaidByMethodAsync(
            db.Payments.Where(payment => payment.ServiceChargeId == serviceChargeId), cancellationToken);
    }

    /// <summary>
    /// The subscription twin: what cancelling a subscription gives back (BUSINESS_RULES.md §4
    /// <i>Cancel</i>).
    /// </summary>
    public static Task<IReadOnlyList<MethodNetPaid>> GetNetPaidByMethodForSubscriptionAsync(
        IAppDbContext db, Guid subscriptionId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);

        return NetPaidByMethodAsync(
            db.Payments.Where(payment => payment.SubscriptionId == subscriptionId), cancellationToken);
    }

    /// <summary>The cafe twin: what cancelling an order gives back (BUSINESS_RULES.md §8).</summary>
    public static Task<IReadOnlyList<MethodNetPaid>> GetNetPaidByMethodForCafeOrderAsync(
        IAppDbContext db, Guid cafeOrderId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);

        return NetPaidByMethodAsync(
            db.Payments.Where(payment => payment.CafeOrderId == cafeOrderId), cancellationToken);
    }

    public static Task<Dictionary<Guid, ItemMoney>> GetMoneyForCafeOrdersAsync(
        IAppDbContext db, IReadOnlyCollection<Guid> cafeOrderIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);

        return MoneyByItemAsync(
            db.Payments
                .Where(payment => payment.CafeOrderId != null && cafeOrderIds.Contains(payment.CafeOrderId.Value))
                .GroupBy(payment => payment.CafeOrderId!.Value),
            cancellationToken);
    }

    public static Task<Dictionary<Guid, ItemMoney>> GetMoneyForServiceChargesAsync(
        IAppDbContext db, IReadOnlyCollection<Guid> serviceChargeIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);

        return MoneyByItemAsync(
            db.Payments
                .Where(payment => payment.ServiceChargeId != null && serviceChargeIds.Contains(payment.ServiceChargeId.Value))
                .GroupBy(payment => payment.ServiceChargeId!.Value),
            cancellationToken);
    }

    private static Task<Dictionary<Guid, ItemMoney>> MoneyByItemAsync(
        IQueryable<IGrouping<Guid, Payment>> paymentsByItem, CancellationToken cancellationToken) =>
        paymentsByItem
            .Select(group => new
            {
                ItemId = group.Key,
                NetPaid = group.Sum(payment => payment.Kind == PaymentKind.Payment ? payment.Amount : -payment.Amount),
                PaidOnline = group.Sum(payment =>
                    payment.Method != PaymentMethod.Online ? 0 : payment.Kind == PaymentKind.Payment ? payment.Amount : -payment.Amount),
            })
            .ToDictionaryAsync(row => row.ItemId, row => new ItemMoney(row.NetPaid, row.PaidOnline), cancellationToken);

    /// <summary>
    /// One row per method, but one per payment «از درگاه»: each came from a card of its own, so each goes
    /// back by a transfer of its own (§17). An item has two of those when it was corrected to more while the
    /// first was at the bank, and the rest was paid there too.
    /// </summary>
    private static async Task<IReadOnlyList<MethodNetPaid>> NetPaidByMethodAsync(
        IQueryable<Payment> payments, CancellationToken cancellationToken)
    {
        // An item has a handful of payments, so they are read and grouped here.
        var rows = await payments
            .Select(payment => new { payment.Id, payment.Kind, payment.Method, payment.Amount })
            .ToListAsync(cancellationToken);

        return rows
            .GroupBy(row => (row.Method, GatewayPaymentId: row.Method == PaymentMethod.Online ? row.Id : (Guid?)null))
            .Select(group => new MethodNetPaid(
                group.Key.Method,
                group.Sum(row => row.Kind == PaymentKind.Payment ? row.Amount : -row.Amount),
                group.Key.GatewayPaymentId))
            .Where(row => row.NetPaid > 0)
            .ToList();
    }
}

/// <summary>What one item's own figures say about its money.</summary>
/// <param name="NetPaid">Payments minus refunds.</param>
/// <param name="PaidOnline">
/// The part of it that came by the gateway (BUSINESS_RULES.md §17): cancelling the item leaves that much to
/// be sent to the member's card, and the desk hands none of it back.
/// </param>
public sealed record ItemMoney(decimal NetPaid, decimal PaidOnline)
{
    public static readonly ItemMoney None = new(0m, 0m);
}

/// <summary>How much is still in credit for one payment method on one item.</summary>
/// <param name="GatewayPaymentId">
/// The one <see cref="Payment"/> this is, when it came by the gateway; <c>null</c> for any other method.
/// </param>
public sealed record MethodNetPaid(PaymentMethod Method, decimal NetPaid, Guid? GatewayPaymentId);
