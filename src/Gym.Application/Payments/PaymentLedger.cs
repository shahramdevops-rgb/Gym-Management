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
    /// The same for several subscriptions in one query, keyed by subscription. One with no payments
    /// at all is missing from the result, so callers read it with a default of zero. So are its cafe and
    /// service twins below.
    /// </summary>
    public static Task<Dictionary<Guid, decimal>> GetNetPaidForSubscriptionsAsync(
        IAppDbContext db, IReadOnlyCollection<Guid> subscriptionIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);

        return NetPaidByItemAsync(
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
    /// Net paid on one item per payment method, only the methods still in credit: what cancelling or voiding
    /// it has to put somewhere, one row for each (<see cref="CancelledMoney"/>).
    /// </summary>
    /// <remarks>
    /// Money already put on a wallet is taken off the way it had come, not off the wallet, so an item whose
    /// money went somewhere has nothing left by any method.
    /// </remarks>
    public static async Task<IReadOnlyList<MethodNetPaid>> GetNetPaidByMethodAsync(
        IAppDbContext db, PaymentTargetKind kind, Guid itemId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);

        var rows = await db.Payments
            .OnItem(kind, itemId)
            .GroupBy(payment => payment.ArrivedBy ?? payment.Method)
            .Select(group => new
            {
                Method = group.Key,
                NetPaid = group.Sum(payment => payment.Kind == PaymentKind.Payment ? payment.Amount : -payment.Amount),
            })
            .Where(row => row.NetPaid > 0)
            .ToListAsync(cancellationToken);

        return rows.ConvertAll(row => new MethodNetPaid(row.Method, row.NetPaid));
    }

    public static Task<Dictionary<Guid, decimal>> GetNetPaidForCafeOrdersAsync(
        IAppDbContext db, IReadOnlyCollection<Guid> cafeOrderIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);

        return NetPaidByItemAsync(
            db.Payments
                .Where(payment => payment.CafeOrderId != null && cafeOrderIds.Contains(payment.CafeOrderId.Value))
                .GroupBy(payment => payment.CafeOrderId!.Value),
            cancellationToken);
    }

    public static Task<Dictionary<Guid, decimal>> GetNetPaidForServiceChargesAsync(
        IAppDbContext db, IReadOnlyCollection<Guid> serviceChargeIds, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);

        return NetPaidByItemAsync(
            db.Payments
                .Where(payment => payment.ServiceChargeId != null && serviceChargeIds.Contains(payment.ServiceChargeId.Value))
                .GroupBy(payment => payment.ServiceChargeId!.Value),
            cancellationToken);
    }

    private static Task<Dictionary<Guid, decimal>> NetPaidByItemAsync(
        IQueryable<IGrouping<Guid, Payment>> paymentsByItem, CancellationToken cancellationToken) =>
        paymentsByItem
            .Select(group => new
            {
                ItemId = group.Key,
                NetPaid = group.Sum(payment => payment.Kind == PaymentKind.Payment ? payment.Amount : -payment.Amount),
            })
            .ToDictionaryAsync(row => row.ItemId, row => row.NetPaid, cancellationToken);
}

/// <summary>How much is still in credit for one payment method on one item.</summary>
public sealed record MethodNetPaid(PaymentMethod Method, decimal NetPaid);
