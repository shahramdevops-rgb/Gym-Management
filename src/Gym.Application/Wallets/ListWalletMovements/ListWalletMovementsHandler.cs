using Gym.Application.Common;
using Gym.Application.Common.Paging;
using Gym.Application.Payments;
using Gym.Application.Subscriptions;
using Gym.Domain.Common;
using Gym.Domain.Members;
using Gym.Domain.Payments;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Wallets.ListWalletMovements;

/// <summary>
/// Everything that moved a member's wallet, newest first, each with what was left after it
/// (BUSINESS_RULES.md §18 <i>Who sees and does what</i>). Owner and Staff.
/// </summary>
/// <remarks>
/// "What was left" is not stored either (ADR 0013). The page starts from what the wallet held before
/// its oldest row and adds its own rows up from there, so an older page costs one sum more and never
/// reads the rows between.
/// </remarks>
public sealed class ListWalletMovementsHandler(IAppDbContext db)
{
    public async Task<Result<PagedResponse<WalletMovementResponse>>> Handle(
        Guid memberId, ListWalletMovementsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var exists = await db.Members.AsNoTracking().AnyAsync(member => member.Id == memberId, cancellationToken);
        if (!exists)
        {
            return Result.Failure<PagedResponse<WalletMovementResponse>>(MemberErrors.NotFound);
        }

        var movements = db.Payments.AsNoTracking().Where(payment => payment.WalletMemberId == memberId);
        var totalCount = await movements.CountAsync(cancellationToken);

        // The rows of one settlement share their moment, so the id has the last word. WalletLedger
        // compares the same two in the same order.
        var page = await movements
            .OrderByDescending(payment => payment.PaidAt)
            .ThenByDescending(payment => payment.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(payment => new
            {
                payment.Id,
                payment.Kind,
                payment.Method,
                payment.ArrivedBy,
                payment.Amount,
                TargetKind = payment.SubscriptionId != null
                    ? PaymentTargetKind.Subscription
                    : payment.ServiceChargeId != null ? PaymentTargetKind.ServiceCharge
                    : payment.CafeOrderId != null ? PaymentTargetKind.CafeOrder : PaymentTargetKind.Wallet,
                TargetId = payment.SubscriptionId ?? payment.ServiceChargeId ?? payment.CafeOrderId ?? memberId,
                SubscriptionPlan = db.Subscriptions
                    .Where(subscription => subscription.Id == payment.SubscriptionId)
                    .Select(subscription => new PlanSummary(
                        subscription.DurationDays, subscription.TotalSessions, subscription.IsSingleSession))
                    .FirstOrDefault(),
                ServiceKind = db.ServiceCharges
                    .Where(charge => charge.Id == payment.ServiceChargeId)
                    .Select(charge => (Domain.ServiceCharges.ServiceChargeKind?)charge.Kind)
                    .FirstOrDefault(),
                payment.ReferenceNumber,
                payment.PaidAt,
                payment.ReceivedByUserId,
                payment.Reason,
            })
            .ToListAsync(cancellationToken);

        var items = new WalletMovementResponse[page.Count];
        if (page.Count > 0)
        {
            var oldest = page[^1];
            var balance = await WalletLedger.GetBalanceBeforeAsync(db, memberId, oldest.PaidAt, oldest.Id, cancellationToken);

            for (var i = page.Count - 1; i >= 0; i--)
            {
                var row = page[i];
                var kind = WalletRules.MovementOf(row.Kind, row.Method);
                balance += WalletRules.Adds(kind) ? row.Amount : -row.Amount;

                items[i] = new WalletMovementResponse(
                    row.Id, kind, row.Amount, balance, row.TargetKind, row.TargetId, row.SubscriptionPlan, row.ServiceKind,
                    row.Method, row.ArrivedBy, row.ReferenceNumber, row.PaidAt, row.ReceivedByUserId, row.Reason);
            }
        }

        return new PagedResponse<WalletMovementResponse>(items, query.Page, query.PageSize, totalCount);
    }
}
