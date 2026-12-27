using Gym.Application.Coaching;
using Gym.Application.Common;
using Gym.Application.Payments;
using Gym.Domain.Common;
using Gym.Domain.Payments;
using Gym.Domain.Subscriptions;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.OnlinePayments.GetMyPurchase;

/// <summary>
/// What became of one of the signed-in member's own purchases (BUSINESS_RULES.md §17), or of a charge of
/// their wallet (§18): the bank sends the browser back to the same page for both. It reads the
/// gym's record only: the return from the bank and the background job are what ask the gateway.
/// </summary>
public sealed class GetMyPurchaseHandler(IAppDbContext db)
{
    public async Task<Result<MyPurchaseResponse>> Handle(Guid siteAccountId, Guid purchaseId, CancellationToken cancellationToken)
    {
        var member = await CoachingAccess.MemberAsync(db, siteAccountId, cancellationToken);
        if (member.IsFailure)
        {
            return Result.Failure<MyPurchaseResponse>(member.Error);
        }

        // Another member's purchase is «not found», like one that does not exist.
        var purchase = await db.OnlinePayments.AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == purchaseId && row.MemberId == member.Value.Id, cancellationToken);
        if (purchase is null)
        {
            return Result.Failure<MyPurchaseResponse>(OnlinePaymentErrors.NotFound);
        }

        var plan = purchase.PaymentId is null || purchase.IsWalletCharge
            ? null
            : await db.Subscriptions.AsNoTracking()
                .Where(row => db.Payments.Any(payment => payment.Id == purchase.PaymentId && payment.SubscriptionId == row.Id))
                .Select(row => new { row.StartDate, row.EndDate })
                .SingleAsync(cancellationToken);

        decimal? balance = null;
        decimal? settledDebt = null;
        if (purchase is { IsWalletCharge: true, PaymentId: { } chargeId })
        {
            balance = await WalletLedger.GetBalanceAsync(db, purchase.MemberId, cancellationToken);
            settledDebt = await WalletLedger.GetSettledByAsync(db, chargeId, cancellationToken);
        }

        return new MyPurchaseResponse(
            purchase.Id,
            purchase.Status,
            purchase is { Status: OnlinePaymentStatus.Open, AcceptedAt: not null },
            purchase.SessionCount,
            purchase.SessionCount is { } sessions ? Subscription.DurationDaysFor(sessions).Value : null,
            purchase.Amount,
            purchase.DiscountAmount,
            purchase.StartedAt,
            purchase.ReferenceNumber,
            plan?.StartDate,
            plan?.EndDate,
            balance,
            settledDebt);
    }
}
