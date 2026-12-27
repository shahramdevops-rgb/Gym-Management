using Gym.Domain.Common;
using Gym.Domain.Common.Text;

namespace Gym.Domain.Discounts;

/// <summary>
/// A code the Owner gives out, which takes something off the price of a plan (BUSINESS_RULES.md §3
/// <i>Discount codes</i>).
/// </summary>
/// <remarks>
/// It is never edited: people may already hold it, so what it promises stays. The Owner stops it, may
/// start it again, and makes another. What the code itself knows is decided here; how often it was used,
/// and whether by this member, is in the sales and is the caller's to ask.
/// </remarks>
public sealed class DiscountCode : Entity
{
    public const int CodeMinLength = 3;
    public const int CodeMaxLength = 20;

    public const int MinPercent = 1;

    /// <summary>Not 100: a plan for nothing is the Owner's free plan, which has a reason (§4).</summary>
    public const int MaxPercent = 99;

    /// <summary>A ceiling for a typing mistake, not a rule of the gym's.</summary>
    public const int MaxMaxUses = 100_000;

    /// <summary>The same for an amount, far above any plan's price.</summary>
    public const decimal MaxAmount = 100_000_000m;

    // For EF Core.
    private DiscountCode()
    {
        Code = string.Empty;
    }

    /// <summary>In capitals with English digits, so one code is written one way (<see cref="Normalize"/>). Unique.</summary>
    public string Code { get; private set; }

    public DiscountKind Kind { get; private set; }

    /// <summary>A whole percentage, or an amount in Toman, by <see cref="Kind"/>.</summary>
    public decimal Value { get; private set; }

    /// <summary>The last day it may be used on, that day included, in the gym's time zone.</summary>
    public DateOnly LastDay { get; private set; }

    /// <summary>How many plans it may be used for in all; <c>null</c> when nobody counts.</summary>
    public int? MaxUses { get; private set; }

    /// <summary>The one member it is for; <c>null</c> when it is anyone's.</summary>
    public Guid? MemberId { get; private set; }

    /// <summary>When the Owner stopped it (UTC); <c>null</c> while it may be used.</summary>
    public DateTimeOffset? StoppedAt { get; private set; }

    /// <summary>Postgres <c>xmin</c>.</summary>
    public uint Version { get; private set; }

    public static Result<DiscountCode> Create(
        string code, DiscountKind kind, decimal value, DateOnly lastDay, int? maxUses, Guid? memberId, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(code);

        var clean = Normalize(code);
        if (!IsValidCode(clean))
        {
            return Result.Failure<DiscountCode>(DiscountErrors.CodeInvalid);
        }

        if (!Enum.IsDefined(kind))
        {
            return Result.Failure<DiscountCode>(DiscountErrors.KindInvalid);
        }

        if (kind == DiscountKind.Percent && !IsValidPercent(value))
        {
            return Result.Failure<DiscountCode>(DiscountErrors.PercentInvalid);
        }

        if (kind == DiscountKind.Amount && !IsValidAmount(value))
        {
            return Result.Failure<DiscountCode>(DiscountErrors.AmountInvalid);
        }

        if (lastDay < today)
        {
            return Result.Failure<DiscountCode>(DiscountErrors.LastDayInPast);
        }

        if (maxUses is < 1 or > MaxMaxUses)
        {
            return Result.Failure<DiscountCode>(DiscountErrors.MaxUsesInvalid);
        }

        return new DiscountCode
        {
            Code = clean,
            Kind = kind,
            Value = value,
            LastDay = lastDay,
            MaxUses = maxUses,
            MemberId = memberId,
        };
    }

    /// <summary>
    /// The one way a code is written: without spaces around it, in capitals, with English digits. A
    /// member's phone may type «۱۲» for 12 and small letters for capitals, and a code copied from a Persian
    /// message may bring its invisible direction marks along.
    /// </summary>
    public static string Normalize(string code)
    {
        ArgumentNullException.ThrowIfNull(code);

        return PersianText.Normalize(code).ToUpperInvariant();
    }

    /// <summary>What the code itself says of this member and this day; its uses are the caller's to count.</summary>
    public Result EnsureUsableBy(Guid memberId, DateOnly today)
    {
        if (StoppedAt is not null)
        {
            return Result.Failure(DiscountErrors.Stopped);
        }

        if (today > LastDay)
        {
            return Result.Failure(DiscountErrors.Expired);
        }

        return MemberId is not null && MemberId != memberId
            ? Result.Failure(DiscountErrors.NotForThisMember)
            : Result.Success();
    }

    /// <summary>
    /// What it takes off <paramref name="fullPrice"/>. A percentage is rounded down to a whole Toman, so
    /// nobody is asked for a part of one.
    /// </summary>
    public Result<AppliedDiscount> ApplyTo(decimal fullPrice)
    {
        var amount = Kind == DiscountKind.Percent ? decimal.Floor(fullPrice * Value / 100m) : Value;

        // Nothing at all to take off is as little of a discount as everything is: a plan priced at 0.
        return amount <= 0 || amount >= fullPrice
            ? Result.Failure<AppliedDiscount>(DiscountErrors.CoversTheWholePrice)
            : new AppliedDiscount(Id, amount);
    }

    /// <summary>Nobody uses it from now on. Stopping a stopped one changes nothing.</summary>
    public void Stop(DateTimeOffset now) => StoppedAt ??= now;

    /// <summary>It may be used again, until its last day.</summary>
    public void Resume() => StoppedAt = null;

    /// <summary>Whether <see cref="Normalize"/>d letters can be a code.</summary>
    public static bool IsValidCode(string code)
    {
        ArgumentNullException.ThrowIfNull(code);

        return code.Length is >= CodeMinLength and <= CodeMaxLength && code.All(char.IsAsciiLetterOrDigit);
    }

    public static bool IsValidPercent(decimal value) => value is >= MinPercent and <= MaxPercent && value % 1 == 0;

    public static bool IsValidAmount(decimal value) => value is > 0 and <= MaxAmount && value % 1 == 0;
}
