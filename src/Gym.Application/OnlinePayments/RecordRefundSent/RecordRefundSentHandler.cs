using Gym.Application.Common;
using Gym.Domain.Common;
using Gym.Domain.Payments;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.OnlinePayments.RecordRefundSent;

/// <summary>
/// The Owner has transferred a cancelled online plan's money to the member's card and writes down the
/// bank's tracking number (BUSINESS_RULES.md §17 <i>Cancelling and giving the money back</i>). It
/// leaves «نیاز به اقدام»; the member reads the number in the app. Owner only.
/// </summary>
/// <remarks>
/// No figure changes: the refund was counted when the plan was cancelled. The number goes on the
/// purchase, not on the refund, because a payment row is never edited (§5). Two records at once are
/// settled by <c>xmin</c>.
/// </remarks>
public sealed class RecordRefundSentHandler(IAppDbContext db, TimeProvider time, ICurrentUser currentUser)
{
    public async Task<Result> Handle(Guid onlinePaymentId, RecordRefundSentCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var purchase = await db.OnlinePayments.SingleOrDefaultAsync(row => row.Id == onlinePaymentId, cancellationToken);
        if (purchase is null)
        {
            return Result.Failure(OnlinePaymentErrors.NotFound);
        }

        // The endpoint's policy requires an authenticated user, so this is a wiring bug if hit.
        var userId = currentUser.UserId
            ?? throw new InvalidOperationException("Recording a refund's transfer was called without an authenticated user.");

        var recorded = purchase.RecordRefundSent(command.TrackingNumber, userId, time.GetUtcNow());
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
