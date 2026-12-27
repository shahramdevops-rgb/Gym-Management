using Gym.Application.Common;
using Gym.Domain.Common;
using Gym.Domain.Discounts;
using Gym.Domain.Payments;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Discounts;

/// <summary>
/// What a typed code takes off a plan's price for one member, or why it takes nothing (BUSINESS_RULES.md
/// §3 <i>Discount codes</i>), in one place for the desk's sales, the app's and what either shows before.
/// </summary>
public static class DiscountRules
{
    /// <summary>
    /// How long a payment just started at the gateway holds its use of the code. The bank's own page
    /// closes sooner; whoever comes back later keeps the discount all the same.
    /// </summary>
    public static readonly TimeSpan HoldFor = TimeSpan.FromMinutes(30);

    /// <summary>For showing the price before it is asked for. It promises nothing: the sale asks again.</summary>
    /// <param name="typedCode">As it was typed. A sale without a code does not ask here; a blank one is no code there is.</param>
    public static async Task<Result<AppliedDiscount>> FindAsync(
        IAppDbContext db, string typedCode, Guid memberId, decimal fullPrice, DateOnly today, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);

        var letters = DiscountCode.Normalize(typedCode);
        if (!DiscountCode.IsValidCode(letters))
        {
            // No code is written like this, and Postgres refuses some of what may be typed or sent.
            return Result.Failure<AppliedDiscount>(DiscountErrors.NotFound);
        }

        var code = await db.DiscountCodes.AsNoTracking().SingleOrDefaultAsync(row => row.Code == letters, cancellationToken);
        if (code is null)
        {
            return Result.Failure<AppliedDiscount>(DiscountErrors.NotFound);
        }

        var usable = code.EnsureUsableBy(memberId, today);
        if (usable.IsFailure)
        {
            return Result.Failure<AppliedDiscount>(usable.Error);
        }

        if (await HasUsedAsync(db, code.Id, memberId, cancellationToken))
        {
            return Result.Failure<AppliedDiscount>(DiscountErrors.AlreadyUsed);
        }

        if (code.MaxUses is { } maxUses && await CountTakenAsync(db, code.Id, memberId, now, cancellationToken) >= maxUses)
        {
            return Result.Failure<AppliedDiscount>(DiscountErrors.UsedUp);
        }

        return code.ApplyTo(fullPrice);
    }

    /// <summary>
    /// The same, for a sale or a payment about to be written. The code's row is locked first, so two
    /// people cannot take its last use together. The caller already holds the member's lock inside its
    /// own transaction (the member first, then the code, everywhere) and saves.
    /// </summary>
    public static async Task<Result<AppliedDiscount>> TakeAsync(
        IAppDbContext db, string typedCode, Guid memberId, decimal fullPrice, DateOnly today, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);

        var letters = DiscountCode.Normalize(typedCode);
        if (DiscountCode.IsValidCode(letters))
        {
            await db.LockDiscountCodeAsync(letters, cancellationToken);
        }

        return await FindAsync(db, typedCode, memberId, fullPrice, today, now, cancellationToken);
    }

    /// <summary>
    /// A plan of theirs that stands, or one being paid for that the gym has said yes to: its plan may be
    /// written any minute, and money that has come is never refused over a code.
    /// </summary>
    private static async Task<bool> HasUsedAsync(IAppDbContext db, Guid codeId, Guid memberId, CancellationToken cancellationToken) =>
        await db.Subscriptions.AnyAsync(
            plan => plan.DiscountCodeId == codeId && plan.MemberId == memberId && plan.CancelledAt == null, cancellationToken)
        || await db.OnlinePayments.AnyAsync(
            payment => payment.DiscountCodeId == codeId && payment.MemberId == memberId
                && payment.Status == OnlinePaymentStatus.Open && payment.AcceptedAt != null,
            cancellationToken);

    /// <summary>
    /// The uses already taken: plans that stand, and other members' payments on their way. This member's
    /// own open payments are not counted, or someone who gave up at the bank would stand in their own way;
    /// nor is one of a member whose plan with the code stands, who is counted by that plan.
    /// </summary>
    private static async Task<int> CountTakenAsync(
        IAppDbContext db, Guid codeId, Guid memberId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var heldSince = now - HoldFor;

        return await db.Subscriptions.CountAsync(
                plan => plan.DiscountCodeId == codeId && plan.CancelledAt == null, cancellationToken)
            + await db.OnlinePayments
                .Where(payment => payment.DiscountCodeId == codeId && payment.MemberId != memberId
                    && payment.Status == OnlinePaymentStatus.Open
                    && (payment.AcceptedAt != null || payment.StartedAt > heldSince)
                    && !db.Subscriptions.Any(plan => plan.DiscountCodeId == codeId
                        && plan.MemberId == payment.MemberId && plan.CancelledAt == null))
                .Select(payment => payment.MemberId)
                .Distinct()
                .CountAsync(cancellationToken);
    }
}
