using Gym.Application.Common;
using Gym.Application.History.ListSales;
using Gym.Domain.Attendances;
using Gym.Domain.Payments;
using Gym.Domain.SiteAuth;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Reports.GetNeedsAttention;

/// <summary>
/// The dashboard's «نیاز به اقدام» lists (BUSINESS_RULES.md §12 <i>Needs attention</i>, roadmap
/// 9.2). Owner only; the endpoint's policy says so.
/// </summary>
/// <remarks>
/// <para>
/// Only membership plans are read: a single visit is one day for one visit (§4) and says nothing
/// about whether a member is staying. The plan lists leave out deactivated members, whom the gym has
/// already let go. The debt list does not: money owed is owed whoever owes it.
/// </para>
/// <para>
/// The cheques and instalments are the one list that is not about members: they are the gym's own
/// payments coming due, on the same panel because the panel is what the Owner reads first.
/// </para>
/// <para>
/// A plan's status is calculated, never stored (§4), so the conditions of
/// <c>Subscription.GetStatus</c> are written out as SQL here, as the snapshot does.
/// </para>
/// </remarks>
public sealed class GetNeedsAttentionHandler(IAppDbContext db, IGymCalendar calendar, SaleRows saleRows)
{
    public async Task<NeedsAttentionResponse> Handle(CancellationToken cancellationToken)
    {
        var today = calendar.Today();

        var runningOut = await RunningOutAsync(today, cancellationToken);
        var left = await LeftAsync(today, cancellationToken);
        var absent = await AbsentAsync(today, cancellationToken);
        var (oldDebts, withoutMember) = await OldDebtsAsync(today, cancellationToken);
        var payablesDue = await PayablesDueAsync(today, cancellationToken);
        var refundsToSend = await RefundsToSendAsync(today, cancellationToken);
        var signInCodeLimitReached = await SignInCodeLimitReachedAsync(today, cancellationToken);

        return new NeedsAttentionResponse(
            today, runningOut, left, absent, oldDebts, withoutMember, payablesDue, refundsToSend, signInCodeLimitReached);
    }

    /// <summary>
    /// What was paid online and cancelled, whose money has not been sent back yet (§17 <i>Cancelling and
    /// giving the money back</i>), the longest waiting first. Deactivated members are not left out: the gym holds
    /// their money whether they come or not.
    /// </summary>
    private async Task<List<RefundToSendResponse>> RefundsToSendAsync(DateOnly today, CancellationToken cancellationToken)
    {
        var owed = await (
                from toSend in db.OnlineRefunds.AsNoTracking()
                join refund in db.Payments.AsNoTracking() on toSend.RefundPaymentId equals refund.Id
                join online in db.OnlinePayments.AsNoTracking() on toSend.OnlinePaymentId equals online.Id
                join member in db.Members.AsNoTracking() on online.MemberId equals member.Id
                where toSend.SentAt == null
                orderby refund.PaidAt, refund.Id
                select new
                {
                    toSend.Id,
                    Source = refund.SubscriptionId != null
                        ? PaymentTargetKind.Subscription
                        : refund.ServiceChargeId != null ? PaymentTargetKind.ServiceCharge : PaymentTargetKind.CafeOrder,
                    online.MemberId,
                    member.FullName,
                    member.PhoneNumber,
                    refund.Amount,
                    online.CardNumber,
                    online.ReferenceNumber,
                    refund.PaidAt,
                })
            .ToListAsync(cancellationToken);

        return owed
            .Select(row =>
            {
                var cancelledOn = calendar.DayOf(row.PaidAt);

                return new RefundToSendResponse(
                    row.Id,
                    row.Source,
                    row.MemberId,
                    row.FullName,
                    row.PhoneNumber,
                    row.Amount,
                    row.CardNumber,
                    row.ReferenceNumber,
                    cancelledOn,
                    today.DayNumber - cancelledOn.DayNumber);
            })
            .ToList();
    }

    /// <summary>The gym's code SMS today, counted as the site's sign-in counts them (§15).</summary>
    private async Task<bool> SignInCodeLimitReachedAsync(DateOnly today, CancellationToken cancellationToken)
    {
        var startOfToday = calendar.StartOfDayUtc(today);
        var sendsToday = await db.SignInCodeSends.CountAsync(send => send.SentAt >= startOfToday, cancellationToken);

        return sendsToday >= SignInCode.MaxSendsPerGymDay;
    }

    /// <summary>
    /// Pending cheques and instalments dated within the next 7 days, today included, and pending ones
    /// past their date, which stay until the Owner marks them (§9 <i>Cheques and instalments</i>).
    /// The earliest date first.
    /// </summary>
    private async Task<List<PayableDueResponse>> PayablesDueAsync(DateOnly today, CancellationToken cancellationToken)
    {
        var dueBy = today.AddDays(ReportThresholds.PayableDueWithinDays);

        return await db.Payables
            .AsNoTracking()
            .Where(payable => payable.PaidAt == null && payable.CancelledAt == null && payable.DueDate <= dueBy)
            .OrderBy(payable => payable.DueDate)
            .ThenBy(payable => payable.Id)
            .Select(payable => new PayableDueResponse(
                payable.Id,
                payable.Kind,
                payable.Payee,
                payable.Amount,
                payable.DueDate,
                payable.Description,
                payable.InstallmentNumber,
                payable.InstallmentCount))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// A plan in its dates and not frozen, with 3 sessions left or fewer (none at all included) or
    /// ending within 5 days, and nothing bought after it: the board's thresholds, for every member
    /// rather than only those inside (§6 <i>The desk panel</i>). A free plan is not listed, since
    /// nobody is reminded to renew one; a free plan bought after a paid one is something bought
    /// after it (§4 <i>Free plan</i>, task 6.5.39).
    /// </summary>
    private async Task<List<RunningOutResponse>> RunningOutAsync(DateOnly today, CancellationToken cancellationToken)
    {
        var expiringBy = today.AddDays(ReportThresholds.ExpiringWithinDays);

        return await (
                from plan in db.Subscriptions.AsNoTracking()
                join member in db.Members.AsNoTracking() on plan.MemberId equals member.Id
                where member.IsActive && !plan.IsSingleSession && !plan.IsFree && plan.CancelledAt == null &&
                    plan.FrozenSince == null && plan.StartDate <= today && plan.EndDate >= today &&
                    (plan.TotalSessions - plan.UsedSessions <= ReportThresholds.LowSessions || plan.EndDate <= expiringBy) &&
                    !db.Subscriptions.Any(next => next.MemberId == plan.MemberId && !next.IsSingleSession &&
                        next.CancelledAt == null && next.StartDate > today)
                orderby plan.EndDate, plan.TotalSessions - plan.UsedSessions, member.FullName
                select new RunningOutResponse(
                    member.Id, member.FullName, member.PhoneNumber, plan.TotalSessions - plan.UsedSessions, plan.EndDate))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// A member whose latest plan ended in the last 30 days, yesterday included and today not (a plan
    /// still covers its last day), with no plan after it. A frozen plan's end date can pass while it
    /// is frozen; its member is away on purpose, not gone, so they are left out. So is a member whose
    /// latest plan was a free one: nobody is reminded to renew it (§4 <i>Free plan</i>, task 6.5.39).
    /// </summary>
    /// <remarks>
    /// A member's live plans never share a date (§4), so the latest end date belongs to one plan, and
    /// it was free exactly when the latest end date among the free plans is that same date.
    /// </remarks>
    private async Task<List<LeftResponse>> LeftAsync(DateOnly today, CancellationToken cancellationToken)
    {
        var since = today.AddDays(-ReportThresholds.RenewalWindowDays);

        var lastPlans = db.Subscriptions
            .AsNoTracking()
            .Where(plan => !plan.IsSingleSession && plan.CancelledAt == null)
            .GroupBy(plan => plan.MemberId)
            .Select(plans => new
            {
                MemberId = plans.Key,
                EndedOn = plans.Max(plan => plan.EndDate),
                LastFreeEndedOn = plans.Where(plan => plan.IsFree).Max(plan => (DateOnly?)plan.EndDate),
                Frozen = plans.Count(plan => plan.FrozenSince != null),
            })
            .Where(last => last.Frozen == 0 && last.EndedOn >= since && last.EndedOn < today &&
                (last.LastFreeEndedOn == null || last.LastFreeEndedOn < last.EndedOn));

        return await (
                from last in lastPlans
                join member in db.Members.AsNoTracking() on last.MemberId equals member.Id
                where member.IsActive
                orderby last.EndedOn descending, member.FullName
                select new LeftResponse(member.Id, member.FullName, member.PhoneNumber, last.EndedOn))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// A member with a plan usable today (§4 <c>Active</c>) and no visit for 10 days or more. Days
    /// away count from the last visit, or from the plan's start when they have not come on it: a plan
    /// bought yesterday is not a member who stopped coming. A cancelled check-in is not a visit; a
    /// cardio-only one is.
    /// </summary>
    private async Task<List<AbsentResponse>> AbsentAsync(DateOnly today, CancellationToken cancellationToken)
    {
        var candidates = await (
                from plan in db.Subscriptions.AsNoTracking()
                join member in db.Members.AsNoTracking() on plan.MemberId equals member.Id
                where member.IsActive && !plan.IsSingleSession && plan.CancelledAt == null &&
                    plan.FrozenSince == null && plan.StartDate <= today && plan.EndDate >= today &&
                    plan.UsedSessions < plan.TotalSessions
                select new
                {
                    member.Id,
                    member.FullName,
                    member.PhoneNumber,
                    plan.StartDate,
                    LastVisitAt = db.Attendances
                        .Where(visit => visit.MemberId == member.Id && visit.CancelledAt == null)
                        .Max(visit => (DateTimeOffset?)visit.CheckedInAt),
                })
            .ToListAsync(cancellationToken);

        return candidates
            .Select(candidate =>
            {
                DateOnly? lastVisitOn = candidate.LastVisitAt is { } moment ? calendar.DayOf(moment) : null;

                return new AbsentResponse(
                    candidate.Id,
                    candidate.FullName,
                    candidate.PhoneNumber,
                    lastVisitOn,
                    Absence.DaysAway(lastVisitOn, candidate.StartDate, today));
            })
            .Where(row => row.DaysAway >= ReportThresholds.AbsentDays)
            .OrderByDescending(row => row.DaysAway)
            .ThenBy(row => row.FullName, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// What each buyer owes on sales recorded more than 30 days ago: the receivables' oldest age
    /// (§12 <i>Receivables</i>), read from the same <see cref="SaleRows"/>, so the list and that
    /// figure always add up to the same amount.
    /// </summary>
    private async Task<(List<OldDebtResponse> Members, decimal WithoutMember)> OldDebtsAsync(
        DateOnly today, CancellationToken cancellationToken)
    {
        var oldBefore = calendar.StartOfDayUtc(today.AddDays(-ReportThresholds.OldDebtDays));

        var owed = await saleRows.Matching(new EverySale())
            .Where(sale => sale.UndoneAt == null && sale.NetPaid < sale.Amount && sale.SoldAt < oldBefore)
            .GroupBy(sale => sale.MemberId)
            .Select(sales => new
            {
                MemberId = sales.Key,
                Owed = sales.Sum(sale => sale.Amount - sale.NetPaid),
                OldestSoldAt = sales.Min(sale => sale.SoldAt),
            })
            .ToListAsync(cancellationToken);

        var memberIds = owed.Where(row => row.MemberId is not null).Select(row => row.MemberId!.Value).ToList();
        var members = await db.Members
            .AsNoTracking()
            .Where(member => memberIds.Contains(member.Id))
            .ToDictionaryAsync(member => member.Id, cancellationToken);

        var rows = owed
            .Where(row => row.MemberId is not null)
            .Select(row =>
            {
                var member = members[row.MemberId!.Value];

                return new OldDebtResponse(
                    member.Id, member.FullName, member.PhoneNumber, row.Owed, calendar.DayOf(row.OldestSoldAt));
            })
            .OrderByDescending(row => row.Owed)
            .ThenBy(row => row.FullName, StringComparer.Ordinal)
            .ToList();

        return (rows, owed.Where(row => row.MemberId is null).Sum(row => row.Owed));
    }

    /// <summary>No range, no member, every kind: everything ever sold.</summary>
    private sealed record EverySale(
        DateOnly? From = null,
        DateOnly? To = null,
        Guid? MemberId = null,
        SaleSource? Source = null,
        SalePaidFilter? Paid = null) : ISalesFilter;
}
