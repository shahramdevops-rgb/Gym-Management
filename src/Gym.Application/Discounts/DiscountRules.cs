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

        var refusals = await RefusalsAsync(db, [code], memberId, today, now, cancellationToken);

        return refusals.TryGetValue(code.Id, out var refusal)
            ? Result.Failure<AppliedDiscount>(refusal)
            : code.ApplyTo(fullPrice);
    }

    /// <summary>
    /// Why this member cannot use some of these codes, by the code's id; one that is missing may be used,
    /// as far as the code goes: what it takes off a price is another question. Asked of all of them at
    /// once, so a list of announcements (§19) asks no more often for ten codes than for one.
    /// </summary>
    public static async Task<IReadOnlyDictionary<Guid, Error>> RefusalsAsync(
        IAppDbContext db, IReadOnlyCollection<DiscountCode> codes, Guid memberId, DateOnly today, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(codes);

        var refusals = new Dictionary<Guid, Error>();
        foreach (var code in codes)
        {
            var usable = code.EnsureUsableBy(memberId, today);
            if (usable.IsFailure)
            {
                refusals[code.Id] = usable.Error;
            }
        }

        var left = codes.Where(code => !refusals.ContainsKey(code.Id)).ToList();
        foreach (var codeId in await UsedByAsync(db, [.. left.Select(code => code.Id)], memberId, cancellationToken))
        {
            refusals[codeId] = DiscountErrors.AlreadyUsed;
        }

        var counted = left.Where(code => code.MaxUses is not null && !refusals.ContainsKey(code.Id)).ToList();
        var taken = await CountTakenAsync(db, [.. counted.Select(code => code.Id)], memberId, now, cancellationToken);
        foreach (var code in counted.Where(code => taken.GetValueOrDefault(code.Id) >= code.MaxUses))
        {
            refusals[code.Id] = DiscountErrors.UsedUp;
        }

        return refusals;
    }

    /// <summary>
    /// Why a code is not worth telling anyone of now: it does not exist, was stopped, is past its last day, or
    /// all its uses are taken (one member's own: they have used it). <c>null</c> when it still works. For a
    /// message that brings one (§10 <i>The broadcast</i>).
    /// </summary>
    /// <remarks>
    /// A payment only started holds its use against the next buyer (<see cref="HoldFor"/>) but is not counted
    /// here: it may come to nothing in minutes, and would stop a broadcast half way.
    /// </remarks>
    public static async Task<Error?> WhyNotToTellAsync(
        IAppDbContext db, Guid codeId, DateOnly today, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);

        var code = await db.DiscountCodes.AsNoTracking().SingleOrDefaultAsync(row => row.Id == codeId, cancellationToken);
        if (code is null)
        {
            return DiscountErrors.CodeNotFound;
        }

        // Anyone's code is asked for a member who is nobody: what is left is what the code says of itself.
        var usable = code.EnsureUsableBy(code.MemberId ?? Guid.Empty, today);
        if (usable.IsFailure)
        {
            return usable.Error;
        }

        var users = UsersOf(db, codeId);
        if (code.MemberId is { } onlyMember && await users.ContainsAsync(onlyMember, cancellationToken))
        {
            return DiscountErrors.AlreadyUsed;
        }

        return code.MaxUses is { } most && await users.CountAsync(cancellationToken) >= most ? DiscountErrors.UsedUp : null;
    }

    /// <summary>
    /// The members who have used a code, each once, as a filter the database runs: a plan of theirs with it
    /// stands, or the gym has said yes to a payment with it.
    /// </summary>
    public static IQueryable<Guid> UsersOf(IAppDbContext db, Guid codeId)
    {
        ArgumentNullException.ThrowIfNull(db);

        return Uses(db).Where(use => use.CodeId == codeId).Select(use => use.MemberId);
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

    /// <summary>The codes among these the member has used.</summary>
    private static async Task<List<Guid>> UsedByAsync(
        IAppDbContext db, List<Guid> codeIds, Guid memberId, CancellationToken cancellationToken) =>
        codeIds.Count == 0
            ? []
            : await Uses(db)
                .Where(use => use.MemberId == memberId && codeIds.Contains(use.CodeId))
                .Select(use => use.CodeId)
                .ToListAsync(cancellationToken);

    /// <summary>
    /// Every use a member has made of a code: on a plan of theirs that stands, or on one being paid for that
    /// the gym has said yes to: its plan may be written any minute, and money that has come is never refused
    /// over a code.
    /// </summary>
    private static IQueryable<CodeUse> Uses(IAppDbContext db) =>
        db.Subscriptions
            .Where(plan => plan.DiscountCodeId != null && plan.CancelledAt == null)
            .Select(plan => new CodeUse { CodeId = plan.DiscountCodeId!.Value, MemberId = plan.MemberId })
            .Union(db.OnlinePayments
                .Where(payment => payment.DiscountCodeId != null
                    && payment.Status == OnlinePaymentStatus.Open && payment.AcceptedAt != null)
                .Select(payment => new CodeUse { CodeId = payment.DiscountCodeId!.Value, MemberId = payment.MemberId }));

    /// <summary>
    /// The uses already taken of each code: plans that stand, and other members' payments on their way. This
    /// member's own open payments are not counted, or someone who gave up at the bank would stand in their
    /// own way; nor is one of a member whose plan with the code stands, who is counted by that plan. A code
    /// nobody has used is missing.
    /// </summary>
    private static async Task<Dictionary<Guid, int>> CountTakenAsync(
        IAppDbContext db, List<Guid> codeIds, Guid memberId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (codeIds.Count == 0)
        {
            return [];
        }

        var heldSince = now - HoldFor;

        // One plan that stands per member and code (a unique index), so a member is one use either way.
        var onPlans = db.Subscriptions
            .Where(plan => plan.DiscountCodeId != null && codeIds.Contains(plan.DiscountCodeId.Value) && plan.CancelledAt == null)
            .Select(plan => new { CodeId = plan.DiscountCodeId!.Value, plan.MemberId });
        var onPayments = db.OnlinePayments
            .Where(payment => payment.DiscountCodeId != null && codeIds.Contains(payment.DiscountCodeId.Value)
                && payment.MemberId != memberId
                && payment.Status == OnlinePaymentStatus.Open
                && (payment.AcceptedAt != null || payment.StartedAt > heldSince))
            .Select(payment => new { CodeId = payment.DiscountCodeId!.Value, payment.MemberId });

        // A union keeps one row for a member found on both sides, or with two payments open.
        return await onPlans.Union(onPayments)
            .GroupBy(use => use.CodeId)
            .Select(uses => new { CodeId = uses.Key, Count = uses.Count() })
            .ToDictionaryAsync(uses => uses.CodeId, uses => uses.Count, cancellationToken);
    }

    /// <summary>Set by name and not by a constructor, so the database can filter on it after the union.</summary>
    private sealed class CodeUse
    {
        public Guid CodeId { get; init; }

        public Guid MemberId { get; init; }
    }
}
