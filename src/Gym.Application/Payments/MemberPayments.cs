using Gym.Application.Common;
using Gym.Domain.Payments;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Payments;

/// <summary>
/// "Whose payment is it", in one place, so the member's history and their month's sum can never
/// count different rows.
/// </summary>
public static class MemberPayments
{
    /// <summary>
    /// Every payment and refund on something the member bought: their subscriptions, service charges
    /// and cafe orders. Read only.
    /// </summary>
    /// <remarks>
    /// Filtered by "belongs to one of this member's items" rather than joined to them, because a
    /// payment has three possible parents and a join would have to become a union.
    /// </remarks>
    public static IQueryable<Payment> PaymentsOfMember(this IAppDbContext db, Guid memberId)
    {
        ArgumentNullException.ThrowIfNull(db);

        return db.Payments.AsNoTracking()
            .Where(payment =>
                db.Subscriptions.Any(subscription =>
                    subscription.Id == payment.SubscriptionId && subscription.MemberId == memberId) ||
                db.ServiceCharges.Any(charge =>
                    charge.Id == payment.ServiceChargeId && charge.MemberId == memberId) ||
                db.CafeOrders.Any(order =>
                    order.Id == payment.CafeOrderId && order.MemberId == memberId));
    }
}
