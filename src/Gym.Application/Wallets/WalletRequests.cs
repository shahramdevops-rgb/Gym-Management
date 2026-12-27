using FluentValidation;

using Gym.Application.Common;
using Gym.Domain.Common;
using Gym.Domain.Payments;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Wallets;

/// <summary>
/// The key the desk sends with each charge and giving back, so the same one sent twice is written once
/// (BUSINESS_RULES.md §18 <i>Charging it</i>, <i>Money back</i>).
/// </summary>
/// <remarks>
/// The balance cannot tell the two apart by itself: a member may really hand over the same amount twice
/// in a minute. Only the form knows that it is sending the same thing again.
/// </remarks>
public static class WalletRequests
{
    /// <summary>
    /// Fails when this request was already written, and says so differently when what was written is not
    /// what is asked now: the desk may have corrected the amount before pressing again. The caller holds
    /// the member's lock, so of two sent at once the second waits here and finds the first; the unique
    /// index holds it whatever the code does.
    /// </summary>
    public static async Task<Result> CheckNewAsync(
        IAppDbContext db, Guid requestId, decimal amount, PaymentMethod method, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);

        var entered = await db.Payments.AsNoTracking()
            .Where(payment => payment.WalletRequestId == requestId)
            .Select(payment => new { payment.Amount, payment.Method })
            .SingleOrDefaultAsync(cancellationToken);
        if (entered is null)
        {
            return Result.Success();
        }

        return Result.Failure(entered.Amount == amount && entered.Method == method
            ? WalletErrors.AlreadyEntered
            : WalletErrors.AlreadyEnteredDifferently);
    }

    public static IRuleBuilderOptions<T, Guid> ValidWalletRequestId<T>(this IRuleBuilderInitial<T, Guid> rule) =>
        rule.NotEmpty()
            .WithErrorCode(WalletErrors.RequestIdRequired.Code).WithMessage(WalletErrors.RequestIdRequired.Description);
}
