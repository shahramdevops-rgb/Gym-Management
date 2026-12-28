using Gym.Application.Common;
using Gym.Domain.Common;
using Gym.Domain.Payments;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Payments.UndoPayment;

/// <summary>
/// «این پول دریافت نشده بود» (BUSINESS_RULES.md §18): the Owner undoes money that was entered and never came.
/// It comes off the money received, nothing goes on the wallet, and what it had paid for is owed again. The
/// thing itself stays, so it works for a plan the member has already used too.
/// </summary>
/// <remarks>
/// The whole handover is undone: a «تسویه یکجا» was one amount taken at once, so if it never came, none of
/// its items was paid.
/// </remarks>
public sealed class UndoPaymentHandler(IAppDbContext db, TimeProvider time, ICurrentUser currentUser)
{
    public async Task<Result<HandoverResponse>> Handle(Guid paymentId, UndoPaymentCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var payment = await db.Payments.AsNoTracking().SingleOrDefaultAsync(row => row.Id == paymentId, cancellationToken);
        if (payment is null)
        {
            return Result.Failure<HandoverResponse>(PaymentErrors.NotFound);
        }

        if (!payment.WasTakenAtTheDesk || await MemberOfAsync(payment, cancellationToken) is not { } memberId)
        {
            return Result.Failure<HandoverResponse>(PaymentErrors.CannotBeUndone);
        }

        // The endpoint's policy requires an authenticated user, so this is a wiring bug if hit.
        var userId = currentUser.UserId
            ?? throw new InvalidOperationException("Undoing a payment was called without an authenticated user.");

        // The lock that every payment and cancel of this member takes, so what still stands is read once and
        // for all: neither a second press nor a cancel at this moment gives the same money back twice.
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        await db.LockMemberAsync(memberId, cancellationToken);

        var standing = await Handovers.StandingWithAsync(db, payment, cancellationToken);
        if (standing.All(row => row.Id != paymentId))
        {
            return Result.Failure<HandoverResponse>(PaymentErrors.NoLongerStands);
        }

        if (standing.Sum(row => row.Amount) != command.Amount)
        {
            return Result.Failure<HandoverResponse>(PaymentErrors.HandoverChanged);
        }

        var response = await Handovers.RespondAsync(db, standing, cancellationToken);
        Handovers.Undo(db, standing, command.Reason, userId, time.GetUtcNow());

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return response;
    }

    /// <summary>Whose item it paid for; <c>null</c> for a guest's and a walk-in's.</summary>
    private async Task<Guid?> MemberOfAsync(Payment payment, CancellationToken cancellationToken)
    {
        if (payment.SubscriptionId is { } subscriptionId)
        {
            return await db.Subscriptions.Where(row => row.Id == subscriptionId)
                .Select(row => (Guid?)row.MemberId).SingleAsync(cancellationToken);
        }

        return payment.ServiceChargeId is { } chargeId
            ? await db.ServiceCharges.Where(row => row.Id == chargeId).Select(row => row.MemberId).SingleAsync(cancellationToken)
            : await db.CafeOrders.Where(row => row.Id == payment.CafeOrderId).Select(row => row.MemberId).SingleAsync(cancellationToken);
    }
}
