using Gym.Application.Common;
using Gym.Domain.Discounts;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Discounts;

/// <summary>Reads discount codes as the Owner sees them, for the list and after each change.</summary>
public static class DiscountCodeReader
{
    public static async Task<List<DiscountCodeResponse>> ReadAsync(
        IAppDbContext db, IQueryable<DiscountCode> codes, DateOnly today, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(codes);

        var rows = await codes
            .Select(code => new
            {
                Code = code,
                MemberFullName = db.Members.Where(member => member.Id == code.MemberId).Select(member => member.FullName).FirstOrDefault(),
                Uses = db.Subscriptions.Count(plan => plan.DiscountCodeId == code.Id && plan.CancelledAt == null),
                Total = db.Subscriptions
                    .Where(plan => plan.DiscountCodeId == code.Id && plan.CancelledAt == null)
                    .Sum(plan => plan.DiscountAmount),
            })
            .ToListAsync(cancellationToken);

        return rows.ConvertAll(row => new DiscountCodeResponse(
            row.Code.Id,
            row.Code.Code,
            row.Code.Kind,
            row.Code.Value,
            row.Code.LastDay,
            row.Code.MaxUses,
            row.Code.MemberId,
            row.MemberFullName,
            StateOf(row.Code, row.Uses, today),
            row.Uses,
            row.Total,
            row.Code.CreatedAt));
    }

    private static DiscountCodeState StateOf(DiscountCode code, int uses, DateOnly today)
    {
        if (code.StoppedAt is not null)
        {
            return DiscountCodeState.Stopped;
        }

        if (today > code.LastDay)
        {
            return DiscountCodeState.Expired;
        }

        return uses >= code.MaxUses ? DiscountCodeState.UsedUp : DiscountCodeState.Active;
    }
}
