using Gym.Application.Common;
using Gym.Application.ServiceCharges;
using Gym.Domain.Common;
using Gym.Domain.Payments;
using Gym.Domain.ServiceCharges;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Payments.RegisterPayment;

/// <summary>
/// Registers a payment against a service charge, partial or in full (BUSINESS_RULES.md §5, §7:
/// "a service charge is paid like anything else"). Owner and Staff.
/// </summary>
/// <remarks>
/// There is no matching refund endpoint, and that is not an omission: a charge that needs
/// correcting is voided with a reason (§7), and the void gives back whatever was collected. A
/// partial refund of a treadmill amount is a void and a fresh, smaller charge.
/// </remarks>
public sealed class RegisterServiceChargePaymentHandler(IAppDbContext db, TimeProvider time, ICurrentUser currentUser)
{
    public async Task<Result<PaymentResponse>> Handle(
        Guid serviceChargeId, RegisterPaymentCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var charge = await db.ServiceCharges.AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == serviceChargeId, cancellationToken);
        if (charge is null)
        {
            return Result.Failure<PaymentResponse>(ServiceChargeErrors.NotFound);
        }

        // "Cannot be overpaid" is a sum-across-rows invariant no check constraint can express, so
        // two payments racing for the same charge are serialized by the charge's lock, the member's
        // as RegisterPaymentHandler does for a subscription, or a guest's visit.
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        await ServiceChargeLock.TakeAsync(db, charge, cancellationToken);

        // Read again under the lock rather than trusted from the read above: voiding the charge and
        // correcting its amount take the same lock, so either one that finished while this request
        // waited is seen here. Whose charge it is never changes.
        var current = await db.ServiceCharges
            .Where(c => c.Id == serviceChargeId)
            .Select(c => new { c.Amount, c.VoidedAt })
            .SingleAsync(cancellationToken);

        // A voided charge owes nothing (§5 Member debt), so there is nothing to pay against it.
        if (current.VoidedAt is not null)
        {
            return Result.Failure<PaymentResponse>(ServiceChargeErrors.AlreadyVoided);
        }

        var netPaid = await PaymentLedger.GetNetPaidForServiceChargeAsync(db, serviceChargeId, cancellationToken);
        var updatedNetPaid = netPaid + command.Amount;
        if (updatedNetPaid > current.Amount)
        {
            return Result.Failure<PaymentResponse>(PaymentErrors.Overpayment);
        }

        var walletMayPay = await WalletSpending.CheckAsync(
            db, command.Method, charge.MemberId, command.Amount,
            [new PaidItem(PaymentTargetKind.ServiceCharge, charge.Kind)], cancellationToken);
        if (walletMayPay.IsFailure)
        {
            return Result.Failure<PaymentResponse>(walletMayPay.Error);
        }

        // The endpoint's policy requires an authenticated user, so this is a wiring bug if hit.
        var userId = currentUser.UserId
            ?? throw new InvalidOperationException("Register payment was called without an authenticated user.");

        var registered = Payment.RegisterForServiceCharge(
            serviceChargeId, command.Amount, command.Method, command.ReferenceNumber, userId, time.GetUtcNow(),
            WalletSpending.WalletOf(command.Method, charge.MemberId));
        if (registered.IsFailure)
        {
            return Result.Failure<PaymentResponse>(registered.Error);
        }

        db.Payments.Add(registered.Value);

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var status = PaymentStatusCalculator.Calculate(current.Amount, updatedNetPaid);

        return PaymentResponse.From(registered.Value, updatedNetPaid, status);
    }
}
