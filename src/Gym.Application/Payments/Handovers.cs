using Gym.Application.Common;
using Gym.Application.Subscriptions;
using Gym.Domain.Payments;
using Gym.Domain.ServiceCharges;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Payments;

/// <summary>
/// Undoing money that never came («این پول دریافت نشده بود», BUSINESS_RULES.md §18). What came or did not
/// come is one handover: a payment taken on its own, or every row of the «تسویه یکجا» it was one of.
/// </summary>
public static class Handovers
{
    /// <summary>
    /// The payments that can still be undone: taken at the desk, for something of a member's that is not
    /// cancelled or voided, and not undone before.
    /// </summary>
    /// <remarks>
    /// Until task 6.5.37 a plan had refunds of its own, not tied to a payment. What such a plan still holds
    /// of each payment cannot be told, so none of them can be undone.
    /// </remarks>
    public static IQueryable<Payment> Standing(IAppDbContext db)
    {
        ArgumentNullException.ThrowIfNull(db);

        return db.Payments.AsNoTracking()
            .Where(payment => payment.Kind == PaymentKind.Payment
                && (payment.Method == PaymentMethod.Cash
                    || payment.Method == PaymentMethod.Card
                    || payment.Method == PaymentMethod.BankTransfer))
            .Where(payment =>
                db.Subscriptions.Any(subscription =>
                    subscription.Id == payment.SubscriptionId && subscription.CancelledAt == null) ||
                db.ServiceCharges.Any(charge =>
                    charge.Id == payment.ServiceChargeId && charge.VoidedAt == null && charge.MemberId != null) ||
                db.CafeOrders.Any(order =>
                    order.Id == payment.CafeOrderId && order.CancelledAt == null && order.MemberId != null))
            .Where(payment => !db.Payments.Any(other =>
                other.UndoesPaymentId == payment.Id
                || (other.Kind == PaymentKind.Refund && other.UndoesPaymentId == null
                    && other.SubscriptionId != null && other.SubscriptionId == payment.SubscriptionId)));
    }

    /// <summary>The standing payments of the handover this payment came in, itself included.</summary>
    public static Task<List<Payment>> StandingWithAsync(IAppDbContext db, Payment payment, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(payment);

        return Standing(db)
            .Where(row => row.Id == payment.Id || (payment.SettlementId != null && row.SettlementId == payment.SettlementId))
            .OrderBy(row => row.PaidAt)
            .ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);
    }

    /// <summary>The standing payments of every handover that paid something of this item.</summary>
    public static async Task<List<Payment>> StandingOfItemAsync(
        IAppDbContext db, PaymentTargetKind kind, Guid itemId, CancellationToken cancellationToken)
    {
        var ofItem = await Standing(db).OnItem(kind, itemId)
            .Select(payment => new { payment.Id, payment.SettlementId })
            .ToListAsync(cancellationToken);
        if (ofItem.Count == 0)
        {
            return [];
        }

        var ids = ofItem.ConvertAll(payment => payment.Id);
        var settlements = ofItem.Select(payment => payment.SettlementId).OfType<Guid>().Distinct().ToList();

        return await Standing(db)
            .Where(row => ids.Contains(row.Id) || (row.SettlementId != null && settlements.Contains(row.SettlementId.Value)))
            .OrderBy(row => row.PaidAt)
            .ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Adds the row that undoes each of these payments. The caller read them under their member's lock, and
    /// saves.
    /// </summary>
    public static IReadOnlyList<Payment> Undo(
        IAppDbContext db, IEnumerable<Payment> standing, string reason, Guid userId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(standing);

        var undone = standing
            .Select(payment => payment.Undo(reason, userId, now))
            .Select(row => row.IsSuccess
                ? row.Value
                // Only desk payments stand, and the reason passed its form's own check.
                : throw new InvalidOperationException($"A payment could not be undone: {row.Error.Code}."))
            .ToList();
        db.Payments.AddRange(undone);

        return undone;
    }

    /// <summary>What each of these payments was for, as the form lists them before the Owner says yes.</summary>
    public static async Task<IReadOnlyList<HandoverItemResponse>> DescribeAsync(
        IAppDbContext db, IReadOnlyCollection<Payment> payments, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(payments);

        var planIds = payments.Select(payment => payment.SubscriptionId).OfType<Guid>().ToList();
        var plans = await db.Subscriptions.AsNoTracking()
            .Where(subscription => planIds.Contains(subscription.Id))
            .ToDictionaryAsync(
                subscription => subscription.Id,
                subscription => new PlanSummary(subscription.DurationDays, subscription.TotalSessions, subscription.IsSingleSession),
                cancellationToken);
        var chargeIds = payments.Select(payment => payment.ServiceChargeId).OfType<Guid>().ToList();
        var charges = await db.ServiceCharges.AsNoTracking()
            .Where(charge => chargeIds.Contains(charge.Id))
            .Select(charge => new { charge.Id, charge.Kind, charge.Description })
            .ToDictionaryAsync(charge => charge.Id, cancellationToken);

        return payments
            .Select(payment =>
            {
                var charge = payment.ServiceChargeId is { } chargeId ? charges[chargeId] : null;

                return new HandoverItemResponse(
                    payment.Id,
                    KindOf(payment),
                    payment.SubscriptionId is { } planId ? plans[planId] : null,
                    charge?.Kind,
                    charge?.Description,
                    payment.Amount);
            })
            .ToList();
    }

    /// <summary>A handover as the Owner reads it before and after undoing it.</summary>
    public static async Task<HandoverResponse> RespondAsync(
        IAppDbContext db, IReadOnlyCollection<Payment> standing, CancellationToken cancellationToken) =>
        new(
            standing.Sum(payment => payment.Amount),
            await DescribeAsync(db, standing, cancellationToken),
            await AlreadyOnWalletAsync(db, standing, cancellationToken));

    /// <summary>
    /// What else came in the same settlements as these payments and is on the wallet by now, its item having
    /// been cancelled before: it no longer stands, so undoing the rest leaves it where it is.
    /// </summary>
    public static async Task<decimal> AlreadyOnWalletAsync(
        IAppDbContext db, IReadOnlyCollection<Payment> standing, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(standing);

        var settlements = standing.Select(payment => payment.SettlementId).OfType<Guid>().Distinct().ToList();

        return settlements.Count == 0
            ? 0m
            : await db.Payments
                .Where(payment => payment.Kind == PaymentKind.Payment
                    && payment.SettlementId != null && settlements.Contains(payment.SettlementId.Value))
                .Where(payment => db.Payments.Any(other =>
                    other.ArrivedBy == payment.Method
                    && ((other.SubscriptionId != null && other.SubscriptionId == payment.SubscriptionId)
                        || (other.ServiceChargeId != null && other.ServiceChargeId == payment.ServiceChargeId)
                        || (other.CafeOrderId != null && other.CafeOrderId == payment.CafeOrderId))))
                .Where(payment => !db.Payments.Any(other => other.UndoesPaymentId == payment.Id))
                .SumAsync(payment => payment.Amount, cancellationToken);
    }

    private static PaymentTargetKind KindOf(Payment payment) =>
        payment.SubscriptionId is not null ? PaymentTargetKind.Subscription
        : payment.ServiceChargeId is not null ? PaymentTargetKind.ServiceCharge
        : PaymentTargetKind.CafeOrder;
}
