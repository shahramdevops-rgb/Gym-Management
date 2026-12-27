using Gym.Application.Common;
using Gym.Domain.Payments;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Payments;

/// <summary>
/// "Whose payment is it", in one place, so the member's history and their month's sum can never
/// disagree about whose rows they read.
/// </summary>
public static class MemberPayments
{
    /// <summary>
    /// Every payment and refund of the member: on something they bought (their subscriptions, service
    /// charges and cafe orders), and what went in and out of their wallet (BUSINESS_RULES.md §18).
    /// Read only.
    /// </summary>
    /// <remarks>
    /// Filtered by "belongs to one of this member's items" rather than joined to them, because a
    /// payment has three possible parents and a join would have to become a union. A wallet's charge
    /// is on none of the three and names the member itself.
    /// </remarks>
    public static IQueryable<Payment> PaymentsOfMember(this IAppDbContext db, Guid memberId)
    {
        ArgumentNullException.ThrowIfNull(db);

        return db.Payments.AsNoTracking()
            .Where(payment =>
                payment.WalletMemberId == memberId ||
                db.Subscriptions.Any(subscription =>
                    subscription.Id == payment.SubscriptionId && subscription.MemberId == memberId) ||
                db.ServiceCharges.Any(charge =>
                    charge.Id == payment.ServiceChargeId && charge.MemberId == memberId) ||
                db.CafeOrders.Any(order =>
                    order.Id == payment.CafeOrderId && order.MemberId == memberId));
    }

    /// <summary>
    /// Only the rows on something bought: a wallet's charge and what was given back from it are left
    /// out. For a sum of what was spent, where a charge would count the same money twice, once when it
    /// went on the wallet and again when it paid for something (§18).
    /// </summary>
    public static IQueryable<Payment> OnItems(this IQueryable<Payment> payments) =>
        payments.Where(payment =>
            payment.SubscriptionId != null || payment.ServiceChargeId != null || payment.CafeOrderId != null);

    /// <summary>Only the rows on one item: a plan, a service charge or a cafe order.</summary>
    public static IQueryable<Payment> OnItem(this IQueryable<Payment> payments, PaymentTargetKind kind, Guid itemId) => kind switch
    {
        PaymentTargetKind.Subscription => payments.Where(payment => payment.SubscriptionId == itemId),
        PaymentTargetKind.ServiceCharge => payments.Where(payment => payment.ServiceChargeId == itemId),
        PaymentTargetKind.CafeOrder => payments.Where(payment => payment.CafeOrderId == itemId),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "A payment is for an item."),
    };
}
