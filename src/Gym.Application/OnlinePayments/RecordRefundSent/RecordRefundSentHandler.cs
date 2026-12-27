using Gym.Application.Common;
using Gym.Domain.Common;
using Gym.Domain.Payments;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.OnlinePayments.RecordRefundSent;

/// <summary>
/// The Owner has transferred to the member's card the money of something paid online and cancelled, and
/// writes down the bank's tracking number (BUSINESS_RULES.md §17 <i>Cancelling and giving the money back</i>). It
/// leaves «نیاز به اقدام»; the member reads the number in the app. Owner only.
/// </summary>
/// <remarks>
/// No figure changes: the refund was counted at the cancel. The number goes on a row of its own, not on the
/// refund's payment, because a payment row is never edited (§5). Two records at once are settled by
/// <c>xmin</c>.
/// </remarks>
public sealed class RecordRefundSentHandler(IAppDbContext db, TimeProvider time, ICurrentUser currentUser)
{
    public async Task<Result> Handle(Guid onlineRefundId, RecordRefundSentCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var refund = await db.OnlineRefunds.SingleOrDefaultAsync(row => row.Id == onlineRefundId, cancellationToken);
        if (refund is null)
        {
            return Result.Failure(OnlinePaymentErrors.RefundNotFound);
        }

        // The endpoint's policy requires an authenticated user, so this is a wiring bug if hit.
        var userId = currentUser.UserId
            ?? throw new InvalidOperationException("Recording a refund's transfer was called without an authenticated user.");

        var recorded = refund.RecordSent(command.TrackingNumber, userId, time.GetUtcNow());
        if (recorded.IsFailure)
        {
            return recorded;
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Result.Failure(OnlinePaymentErrors.ChangedConcurrently);
        }

        return Result.Success();
    }
}
