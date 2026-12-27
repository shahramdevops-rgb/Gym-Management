using Gym.Application.Coaching;
using Gym.Application.Common;
using Gym.Application.Pricing;
using Gym.Domain.Common;
using Gym.Domain.Discounts;
using Gym.Domain.Members;
using Gym.Domain.Pricing;
using Gym.Domain.Subscriptions;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Discounts.PreviewDiscount;

/// <summary>
/// What a plan would cost a member with a code, or why the code takes nothing off (BUSINESS_RULES.md §3
/// <i>Discount codes</i>): asked by the desk for the member in front of it, and by a member for themselves.
/// Nothing is held by it; the sale asks again.
/// </summary>
public sealed class PreviewDiscountHandler(IAppDbContext db, IGymCalendar calendar, TimeProvider time)
{
    public async Task<Result<DiscountedPriceResponse>> ForMemberAsync(
        Guid memberId, PreviewDiscountQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        return await db.Members.AnyAsync(member => member.Id == memberId, cancellationToken)
            ? await PreviewAsync(memberId, query, cancellationToken)
            : Result.Failure<DiscountedPriceResponse>(MemberErrors.NotFound);
    }

    public async Task<Result<DiscountedPriceResponse>> ForSiteAccountAsync(
        Guid siteAccountId, PreviewDiscountQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        var member = await CoachingAccess.MemberAsync(db, siteAccountId, cancellationToken);

        return member.IsFailure
            ? Result.Failure<DiscountedPriceResponse>(member.Error)
            : await PreviewAsync(member.Value.Id, query, cancellationToken);
    }

    private async Task<Result<DiscountedPriceResponse>> PreviewAsync(
        Guid memberId, PreviewDiscountQuery query, CancellationToken cancellationToken)
    {
        var days = Subscription.DurationDaysFor(query.SessionCount);
        if (days.IsFailure)
        {
            return Result.Failure<DiscountedPriceResponse>(days.Error);
        }

        var prices = await PriceLists.CurrentAsync(db, cancellationToken);
        if (prices.SessionPrice is not { } sessionPrice)
        {
            return Result.Failure<DiscountedPriceResponse>(PricingErrors.SessionPriceNotSet);
        }

        var fullPrice = query.SessionCount * sessionPrice;
        var found = await DiscountRules.FindAsync(
            db, query.Code, memberId, fullPrice, calendar.Today(), time.GetUtcNow(), cancellationToken);
        if (found.IsFailure)
        {
            return Result.Failure<DiscountedPriceResponse>(found.Error);
        }

        var discount = found.Value;

        return new DiscountedPriceResponse(DiscountCode.Normalize(query.Code), fullPrice, discount.Amount, fullPrice - discount.Amount);
    }
}
