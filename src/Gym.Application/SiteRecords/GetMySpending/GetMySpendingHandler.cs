using Gym.Application.Coaching;
using Gym.Application.Common;
using Gym.Application.Payments;
using Gym.Application.Reports;
using Gym.Domain.Common;
using Gym.Domain.Payments;
using Gym.Domain.ServiceCharges;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.SiteRecords.GetMySpending;

/// <summary>
/// «هزینه‌های من»: what the signed-in member paid the gym in a month, less what was given back, by the
/// day the money moved (BUSINESS_RULES.md §15 <i>What the month cost</i>).
/// </summary>
/// <remarks>
/// The total is added up from the parts, so the two can never disagree. What is still owed is not here:
/// it is the debt's (<c>GetMyDebtHandler</c>), and is counted here the day it is paid.
/// </remarks>
public sealed class GetMySpendingHandler(IAppDbContext db, IGymCalendar calendar)
{
    public async Task<Result<MySpendingResponse>> Handle(
        Guid siteAccountId, GetMySpendingQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var member = await CoachingAccess.MemberAsync(db, siteAccountId, cancellationToken);
        if (member.IsFailure)
        {
            return Result.Failure<MySpendingResponse>(member.Error);
        }

        // The validator has made sure both are there and in order.
        var start = calendar.StartOfDayUtc(query.From!.Value);
        var end = calendar.StartOfDayUtc(query.To!.Value.AddDays(1));

        // A wallet's charge is not a cost yet: it is counted the day it pays for something (§18).
        var payments = await db.PaymentsOfMember(member.Value.Id)
            .OnItems()
            .Where(payment => payment.PaidAt >= start && payment.PaidAt < end)
            .Select(payment => new
            {
                Amount = payment.Kind == PaymentKind.Payment ? payment.Amount : -payment.Amount,
                IsSingleSession = db.Subscriptions
                    .Where(subscription => subscription.Id == payment.SubscriptionId)
                    .Select(subscription => (bool?)subscription.IsSingleSession)
                    .FirstOrDefault(),
                ServiceKind = db.ServiceCharges
                    .Where(charge => charge.Id == payment.ServiceChargeId)
                    .Select(charge => (ServiceChargeKind?)charge.Kind)
                    .FirstOrDefault(),
                IsCafeOrder = payment.CafeOrderId != null,
            })
            .ToListAsync(cancellationToken);

        var parts = payments
            .GroupBy(payment => RevenueSources.Of(payment.IsSingleSession, payment.ServiceKind, payment.IsCafeOrder))
            .Select(group => new MySpendingPartResponse(group.Key, group.Sum(payment => payment.Amount)))
            .Where(part => part.Amount != 0)
            .OrderBy(part => part.Source)
            .ToList();

        return new MySpendingResponse(parts.Sum(part => part.Amount), parts);
    }
}
