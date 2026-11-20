using Gym.Application.Common;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Reports.GetFreePlans;

/// <summary>
/// The free plans the Owner gave in a range (BUSINESS_RULES.md §12 <i>Free plans</i>, task 6.5.39):
/// by the day each was given, cancelled ones left out, newest first. Owner only; the endpoint's
/// policy says so.
/// </summary>
/// <remarks>
/// The rows are few (a handful a month at most), so they are read whole and their status is
/// worked out in C#, by the entity's own rule, rather than written out again as SQL.
/// </remarks>
public sealed class GetFreePlansHandler(IAppDbContext db, IGymCalendar calendar)
{
    public async Task<FreePlansResponse> Handle(GetFreePlansQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var from = query.From!.Value;
        var to = query.To!.Value;
        var start = calendar.StartOfDayUtc(from);
        var end = calendar.StartOfDayUtc(to.AddDays(1));
        var today = calendar.Today();

        var rows = await (
                from plan in db.Subscriptions.AsNoTracking()
                join member in db.Members.AsNoTracking() on plan.MemberId equals member.Id
                where plan.IsFree && plan.CancelledAt == null && plan.CreatedAt >= start && plan.CreatedAt < end
                orderby plan.CreatedAt descending, plan.Id descending
                select new { Plan = plan, member.FullName, member.PhoneNumber })
            .ToListAsync(cancellationToken);

        var plans = rows
            .Select(row => new FreePlanResponse(
                row.Plan.Id,
                row.Plan.MemberId,
                row.FullName,
                row.PhoneNumber,
                row.Plan.TotalSessions,
                row.Plan.UsedSessions,
                row.Plan.StartDate,
                row.Plan.EndDate,
                row.Plan.GetStatus(today),
                // A free plan always has its reason: the check constraint holds it.
                row.Plan.FreeReason ?? string.Empty,
                row.Plan.CreatedAt))
            .ToList();

        return new FreePlansResponse(from, to, plans);
    }
}
