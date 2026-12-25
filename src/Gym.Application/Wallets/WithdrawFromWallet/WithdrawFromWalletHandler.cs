using Gym.Application.Common;
using Gym.Application.Payments;
using Gym.Domain.Common;
using Gym.Domain.Members;
using Gym.Domain.Payments;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Wallets.WithdrawFromWallet;

/// <summary>
/// Gives a member all or part of their balance back (پس دادن موجودی, BUSINESS_RULES.md §18 <i>Money
/// back</i>). Owner only.
/// </summary>
/// <remarks>
/// It asks neither the switch nor whether the member is active: the money is theirs, and a member who
/// leaves the gym is the one most likely to want it back.
/// <para>
/// A wallet that was ever charged online is given back by bank transfer, with its tracking number: in
/// cash, the gym would be a way to turn anyone's card into cash. A charge the desk entered by mistake
/// goes back the way it came, and never more than the desk took that way.
/// </para>
/// </remarks>
public sealed class WithdrawFromWalletHandler(IAppDbContext db, TimeProvider time, ICurrentUser currentUser)
{
    public async Task<Result<WalletChangeResponse>> Handle(
        Guid memberId, WithdrawFromWalletCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var exists = await db.Members.AsNoTracking().AnyAsync(member => member.Id == memberId, cancellationToken);
        if (!exists)
        {
            return Result.Failure<WalletChangeResponse>(MemberErrors.NotFound);
        }

        // The balance is read under the lock every payment from this wallet also takes, so money
        // being spent at this moment cannot be given back as well.
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        await db.LockMemberAsync(memberId, cancellationToken);

        // Before the balance, which the first of the two may have emptied.
        var isNew = await WalletRequests.CheckNewAsync(db, command.RequestId, command.Amount, command.Method, cancellationToken);
        if (isNew.IsFailure)
        {
            return Result.Failure<WalletChangeResponse>(isNew.Error);
        }

        var balance = await WalletLedger.GetBalanceAsync(db, memberId, cancellationToken);
        if (command.Amount > balance)
        {
            return Result.Failure<WalletChangeResponse>(WalletErrors.NotEnoughBalance);
        }

        var mayLeave = await CheckWayOutAsync(memberId, command, cancellationToken);
        if (mayLeave.IsFailure)
        {
            return Result.Failure<WalletChangeResponse>(mayLeave.Error);
        }

        // The endpoint's policy requires an authenticated user, so this is a wiring bug if hit.
        var userId = currentUser.UserId
            ?? throw new InvalidOperationException("Withdraw from wallet was called without an authenticated user.");

        var registered = Payment.RegisterWalletWithdrawal(
            memberId, command.Amount, command.Method, command.ReferenceNumber, command.Reason, userId, time.GetUtcNow(),
            command.RequestId);
        if (registered.IsFailure)
        {
            return Result.Failure<WalletChangeResponse>(registered.Error);
        }

        db.Payments.Add(registered.Value);

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return WalletChangeResponse.From(registered.Value, balance - command.Amount);
    }

    /// <summary>By which way the money may go. Under the member's lock, so an online charge written now is seen.</summary>
    private async Task<Result> CheckWayOutAsync(
        Guid memberId, WithdrawFromWalletCommand command, CancellationToken cancellationToken)
    {
        if (!await WalletLedger.WasChargedOnlineAsync(db, memberId, cancellationToken))
        {
            return Result.Success();
        }

        if (command.IsDeskMistake)
        {
            var taken = await WalletLedger.GetTakenAtTheDeskAsync(db, memberId, command.Method, cancellationToken);

            return command.Amount > taken
                ? Result.Failure(WalletErrors.MoreThanTheDeskTook)
                : Result.Success();
        }

        if (command.Method != PaymentMethod.BankTransfer)
        {
            return Result.Failure(WalletErrors.BankTransferOnly);
        }

        return string.IsNullOrWhiteSpace(command.ReferenceNumber)
            ? Result.Failure(WalletErrors.TrackingNumberRequired)
            : Result.Success();
    }
}
