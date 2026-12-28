using Gym.Application.Common;
using Gym.Domain.Cafe;
using Gym.Domain.Common;
using Gym.Domain.Payments;
using Gym.Domain.ServiceCharges;
using Gym.Domain.Subscriptions;

namespace Gym.Application.Payments;

/// <summary>
/// Where the money of what is cancelled or voided goes (BUSINESS_RULES.md §18 <i>What is cancelled goes to
/// the wallet first</i>), in one place for a plan, a هوازی, a sale at the desk and a cafe order.
/// </summary>
/// <remarks>
/// <para>
/// <b>A member's goes on their wallet</b>, however it was paid, and whether it leaves the gym is decided
/// there. The wallet's two switches are not asked, nor the most it may hold: they are for charging.
/// </para>
/// <para>
/// <b>The rest goes back the way it came</b>, one refund per method: a guest and a walk-in have no wallet,
/// and the money of فروشگاه, آنالیز and متفرقه is someone else's (§12).
/// </para>
/// </remarks>
public static class CancelledMoney
{
    /// <summary>
    /// Writes a row per payment method still in credit for <paramref name="item"/>, and none when nothing
    /// was paid. The caller has cancelled it, holds its lock, and saves.
    /// </summary>
    /// <param name="reason">The cancel's own.</param>
    public static Task ReturnAsync(
        IAppDbContext db, CancelledItem item, string reason, Guid userId, DateTimeOffset now, CancellationToken cancellationToken) =>
        ReturnAsync(db, item, reason, undone: [], userId, now, cancellationToken);

    /// <summary>The same, for a form where the Owner may say that the money never came.</summary>
    /// <param name="neverReceived">
    /// Set when the Owner says that what the desk entered as taken for it never came: that part goes nowhere,
    /// and all that was entered in the same handover is undone with it (<see cref="Handovers"/>). It is the
    /// whole of it as the Owner read it; when money has come or gone since, nothing is undone
    /// (<see cref="PaymentErrors.HandoverChanged"/>). See <see cref="CheckMayUndo"/>.
    /// </param>
    public static async Task<Result> ReturnOrUndoAsync(
        IAppDbContext db, CancelledItem item, string reason, decimal? neverReceived, Guid userId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(item);

        IReadOnlyList<Payment> undone = [];
        if (neverReceived is { } shown)
        {
            var standing = await Handovers.StandingOfItemAsync(db, item.Kind, item.Id, cancellationToken);
            if (standing.Sum(payment => payment.Amount) != shown)
            {
                return Result.Failure(PaymentErrors.HandoverChanged);
            }

            undone = Handovers.Undo(db, standing, reason, userId, now);
        }

        await ReturnAsync(db, item, reason, undone, userId, now, cancellationToken);

        return Result.Success();
    }

    /// <param name="undone">Rows just added for payments that never came; the rest of the item's money goes on.</param>
    private static async Task ReturnAsync(
        IAppDbContext db, CancelledItem item, string reason, IReadOnlyList<Payment> undone, Guid userId, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        foreach (var (method, netPaid) in await PaymentLedger.GetNetPaidByMethodAsync(db, item.Kind, item.Id, cancellationToken))
        {
            var left = netPaid - undone.Where(row => row.Method == method && IsOn(row, item)).Sum(row => row.Amount);
            if (left <= 0)
            {
                continue;
            }

            var returned = item.WalletMemberId is { } memberId
                ? Payment.ReturnToWallet(item.Kind, item.Id, left, method, reason, userId, now, memberId)
                : Payment.GiveBack(item.Kind, item.Id, left, method, reason, userId, now);
            if (returned.IsFailure)
            {
                // The amount comes from rows this application wrote and the reason passed the cancel's own
                // check, so a failure here is a bug rather than something a user can cause.
                throw new InvalidOperationException(
                    $"The money of a cancelled item could not be written: {returned.Error.Code}.");
            }

            db.Payments.Add(returned.Value);
        }
    }

    /// <summary>Staff cancel a هوازی and a cafe order too, but only the Owner says that its money never came.</summary>
    public static Result CheckMayUndo(decimal? neverReceived, ICurrentUser currentUser)
    {
        ArgumentNullException.ThrowIfNull(currentUser);

        return neverReceived is not null && !currentUser.IsOwner
            ? Result.Failure(PaymentErrors.OnlyTheOwnerUndoes)
            : Result.Success();
    }

    private static bool IsOn(Payment row, CancelledItem item) =>
        (row.SubscriptionId ?? row.ServiceChargeId ?? row.CafeOrderId) == item.Id;
}

/// <summary>Something cancelled or voided, as far as its money is concerned.</summary>
/// <param name="WalletMemberId">
/// Whose wallet its money goes on; <c>null</c> when it goes back the way it came.
/// </param>
public sealed record CancelledItem(PaymentTargetKind Kind, Guid Id, Guid? WalletMemberId)
{
    public static CancelledItem Of(Subscription subscription)
    {
        ArgumentNullException.ThrowIfNull(subscription);

        return new CancelledItem(PaymentTargetKind.Subscription, subscription.Id, subscription.MemberId);
    }

    public static CancelledItem Of(ServiceCharge charge)
    {
        ArgumentNullException.ThrowIfNull(charge);

        return new CancelledItem(
            PaymentTargetKind.ServiceCharge,
            charge.Id,
            WalletRules.CanPayFor(PaymentTargetKind.ServiceCharge, charge.Kind) ? charge.MemberId : null);
    }

    public static CancelledItem Of(CafeOrder order)
    {
        ArgumentNullException.ThrowIfNull(order);

        return new CancelledItem(PaymentTargetKind.CafeOrder, order.Id, order.MemberId);
    }
}
