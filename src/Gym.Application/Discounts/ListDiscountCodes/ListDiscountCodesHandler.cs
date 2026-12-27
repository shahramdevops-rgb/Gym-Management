using Gym.Application.Common;
using Gym.Application.Common.Paging;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Discounts.ListDiscountCodes;

/// <summary>Every discount code, the newest first (BUSINESS_RULES.md §3 <i>Discount codes</i>). Owner only.</summary>
public sealed class ListDiscountCodesHandler(IAppDbContext db, IGymCalendar calendar)
{
    public async Task<PagedResponse<DiscountCodeResponse>> Handle(ListDiscountCodesQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var codes = db.DiscountCodes.AsNoTracking();
        var totalCount = await codes.CountAsync(cancellationToken);

        // Id breaks ties so paging never repeats or skips a row.
        var page = codes
            .OrderByDescending(code => code.CreatedAt)
            .ThenByDescending(code => code.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize);

        return new PagedResponse<DiscountCodeResponse>(
            await DiscountCodeReader.ReadAsync(db, page, calendar.Today(), cancellationToken), query.Page, query.PageSize, totalCount);
    }
}
