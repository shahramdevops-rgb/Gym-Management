using Gym.Application.Common;
using Gym.Domain.Common;
using Gym.Domain.Payments;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Payments.PreviewCancel;

/// <summary>
/// <c>GET /api/payments/cancel-preview</c>: where the money of a plan, a service charge or a cafe order would
/// go if it were cancelled now, for the question the desk answers first (BUSINESS_RULES.md §18). It writes
/// nothing; the cancel works it out again under the lock.
/// </summary>
public sealed class PreviewCancelHandler(IAppDbContext db)
{
    public async Task<Result<CancelPreviewResponse>> Handle(PreviewCancelQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var found = await FindAsync(query.TargetKind, query.TargetId, cancellationToken);
        if (found is not { } item)
        {
            return Result.Failure<CancelPreviewResponse>(PaymentErrors.TargetNotFound);
        }

        var paid = (await PaymentLedger.GetNetPaidByMethodAsync(db, item.Kind, item.Id, cancellationToken)).Sum(row => row.NetPaid);
        if (item.WalletMemberId is null || paid == 0)
        {
            return new CancelPreviewResponse(ToWallet: 0m, GivenBack: paid, TakenAtTheDesk: 0m, PaidTogether: [], ToUndo: 0m, AlreadyOnWallet: 0m);
        }

        var standing = await Handovers.StandingOfItemAsync(db, item.Kind, item.Id, cancellationToken);
        var ofItem = standing.Where(payment => IsOn(payment, item.Id)).ToList();

        return new CancelPreviewResponse(
            ToWallet: paid,
            GivenBack: 0m,
            TakenAtTheDesk: ofItem.Sum(payment => payment.Amount),
            PaidTogether: await Handovers.DescribeAsync(db, standing.Except(ofItem).ToList(), cancellationToken),
            ToUndo: standing.Sum(payment => payment.Amount),
            AlreadyOnWallet: await Handovers.AlreadyOnWalletAsync(db, standing, cancellationToken));
    }

    private async Task<CancelledItem?> FindAsync(PaymentTargetKind kind, Guid id, CancellationToken cancellationToken)
    {
        switch (kind)
        {
            case PaymentTargetKind.Subscription:
                var plan = await db.Subscriptions.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, cancellationToken);
                return plan is null ? null : CancelledItem.Of(plan);

            case PaymentTargetKind.ServiceCharge:
                var charge = await db.ServiceCharges.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, cancellationToken);
                return charge is null ? null : CancelledItem.Of(charge);

            case PaymentTargetKind.CafeOrder:
                var order = await db.CafeOrders.AsNoTracking().SingleOrDefaultAsync(row => row.Id == id, cancellationToken);
                return order is null ? null : CancelledItem.Of(order);

            default:
                // A wallet is nothing that can be cancelled.
                return null;
        }
    }

    private static bool IsOn(Payment payment, Guid itemId) =>
        (payment.SubscriptionId ?? payment.ServiceChargeId ?? payment.CafeOrderId) == itemId;
}

/// <param name="TargetKind">What would be cancelled: a plan, a service charge or a cafe order.</param>
public sealed record PreviewCancelQuery(PaymentTargetKind TargetKind, Guid TargetId);

/// <summary>Where the money of one item goes when it is cancelled; all zero when nothing was paid.</summary>
/// <param name="ToWallet">What goes on its member's wallet.</param>
/// <param name="GivenBack">
/// What goes back the way it came: a guest's or a walk-in's, and that of فروشگاه, آنالیز and متفرقه.
/// </param>
/// <param name="TakenAtTheDesk">
/// The part of <paramref name="ToWallet"/> the desk entered as taken, which the Owner may say never came.
/// Zero when there is none.
/// </param>
/// <param name="PaidTogether">
/// The other things paid in the same «تسویه یکجا»: saying that the money never came undoes their payments
/// too, and they are owed again.
/// </param>
/// <param name="ToUndo">
/// All that saying so undoes: <paramref name="TakenAtTheDesk"/> and what <paramref name="PaidTogether"/> lists.
/// It is sent back with the cancel, so nothing that was entered since is undone unread.
/// </param>
/// <param name="AlreadyOnWallet">As in <see cref="HandoverResponse.AlreadyOnWallet"/>.</param>
public sealed record CancelPreviewResponse(
    decimal ToWallet,
    decimal GivenBack,
    decimal TakenAtTheDesk,
    IReadOnlyList<HandoverItemResponse> PaidTogether,
    decimal ToUndo,
    decimal AlreadyOnWallet);
