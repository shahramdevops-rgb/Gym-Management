using Gym.Domain.Common;
using Gym.Domain.Discounts;

namespace Gym.Domain.Announcements;

/// <summary>
/// Something the Owner tells the members in their app (اعلان, BUSINESS_RULES.md §19): a title, a text,
/// who it is for, the last day it is shown, and a discount code if there is one.
/// </summary>
/// <remarks>
/// It is never edited: some have already read it. The Owner takes it back and writes another. Who it is
/// for is asked as a member opens the app (<see cref="IsFor"/>) and is not kept as a row per member, so
/// someone whose plan is over tomorrow sees it tomorrow.
/// </remarks>
public sealed class Announcement : Entity
{
    public const int TitleMaxLength = 80;

    public const int TextMaxLength = 1000;

    public const int MinEndedWithinDays = 1;

    /// <summary>A ceiling for a typing mistake, not a rule of the gym's.</summary>
    public const int MaxEndedWithinDays = 3650;

    // For EF Core.
    private Announcement()
    {
        Title = string.Empty;
        Text = string.Empty;
    }

    public string Title { get; private set; }

    /// <summary>Trimmed, its line breaks written <c>\n</c>.</summary>
    public string Text { get; private set; }

    public AnnouncementAudience Audience { get; private set; }

    /// <summary>How long ago a plan may have ended; set exactly for <see cref="AnnouncementAudience.PlanEnded"/>.</summary>
    public int? EndedWithinDays { get; private set; }

    /// <summary>The one member it is for; set exactly for <see cref="AnnouncementAudience.OneMember"/>.</summary>
    public Guid? MemberId { get; private set; }

    /// <summary>The last day it is shown, that day included, in the gym's time zone.</summary>
    public DateOnly LastDay { get; private set; }

    /// <summary>The discount code it brings; <c>null</c> for one that only tells something.</summary>
    public Guid? DiscountCodeId { get; private set; }

    /// <summary>When the Owner took it back (UTC); <c>null</c> while it may be shown.</summary>
    public DateTimeOffset? TakenBackAt { get; private set; }

    /// <summary>Postgres <c>xmin</c>.</summary>
    public uint Version { get; private set; }

    /// <param name="endedWithinDays">Read only for <see cref="AnnouncementAudience.PlanEnded"/>.</param>
    /// <param name="memberId">Read only for <see cref="AnnouncementAudience.OneMember"/>.</param>
    /// <param name="code">The code it brings, as it is now.</param>
    public static Result<Announcement> Create(
        string title,
        string text,
        AnnouncementAudience audience,
        int? endedWithinDays,
        Guid? memberId,
        DateOnly lastDay,
        DiscountCode? code,
        DateOnly today)
    {
        var cleanTitle = NormalizeTitle(title);
        var cleanText = NormalizeText(text);
        var days = audience == AnnouncementAudience.PlanEnded ? endedWithinDays : null;
        var onlyMember = audience == AnnouncementAudience.OneMember ? memberId : null;

        var error = WordsError(cleanTitle, cleanText)
            ?? AudienceError(audience, days, onlyMember)
            ?? (lastDay < today ? AnnouncementErrors.LastDayInPast : null)
            ?? CodeError(code, onlyMember, lastDay, today);
        if (error is not null)
        {
            return Result.Failure<Announcement>(error);
        }

        return new Announcement
        {
            Title = cleanTitle,
            Text = cleanText,
            Audience = audience,
            EndedWithinDays = days,
            MemberId = onlyMember,
            LastDay = lastDay,
            DiscountCodeId = code?.Id,
        };
    }

    public static string NormalizeTitle(string title)
    {
        ArgumentNullException.ThrowIfNull(title);

        return title.Trim();
    }

    /// <summary>Trimmed at both ends, every line break written <c>\n</c>, whatever the browser sent.</summary>
    public static string NormalizeText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        return text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Trim();
    }

    /// <summary>Whether the app shows it on this day to those it is for.</summary>
    public bool IsShownOn(DateOnly today) => TakenBackAt is null && today <= LastDay;

    /// <summary>Whether it is for this member, as they stand today.</summary>
    public bool IsFor(AnnouncementRecipient recipient, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(recipient);

        return Audience switch
        {
            AnnouncementAudience.ActiveMembers => recipient.IsGymMember,
            AnnouncementAudience.PlanEnded => recipient.PlansOverSince is { } day
                && day >= today.AddDays(-EndedWithinDays!.Value),
            AnnouncementAudience.OneMember => recipient.MemberId == MemberId,
            _ => throw new InvalidOperationException($"Unknown audience {Audience}."),
        };
    }

    /// <summary>It leaves the app at once. Taking back one already taken back changes nothing.</summary>
    public void TakeBack(DateTimeOffset now) => TakenBackAt ??= now;

    private static Error? WordsError(string title, string text)
    {
        if (title.Length == 0)
        {
            return AnnouncementErrors.TitleRequired;
        }

        if (title.Length > TitleMaxLength)
        {
            return AnnouncementErrors.TitleTooLong;
        }

        if (text.Length == 0)
        {
            return AnnouncementErrors.TextRequired;
        }

        return text.Length > TextMaxLength ? AnnouncementErrors.TextTooLong : null;
    }

    private static Error? AudienceError(AnnouncementAudience audience, int? endedWithinDays, Guid? memberId) => audience switch
    {
        AnnouncementAudience.ActiveMembers => null,
        AnnouncementAudience.PlanEnded => endedWithinDays is >= MinEndedWithinDays and <= MaxEndedWithinDays
            ? null
            : AnnouncementErrors.EndedWithinDaysInvalid,
        AnnouncementAudience.OneMember => memberId is null ? AnnouncementErrors.MemberRequired : null,
        _ => AnnouncementErrors.AudienceInvalid,
    };

    private static Error? CodeError(DiscountCode? code, Guid? memberId, DateOnly lastDay, DateOnly today)
    {
        if (code is null)
        {
            return null;
        }

        if (code.MemberId is not null && code.MemberId != memberId)
        {
            return AnnouncementErrors.CodeIsOneMembers;
        }

        // Whose it is was asked above, so what is left is whether it still works: stopped, or past its day.
        var usable = code.EnsureUsableBy(code.MemberId ?? Guid.Empty, today);
        if (usable.IsFailure)
        {
            return usable.Error;
        }

        return lastDay > code.LastDay ? AnnouncementErrors.LastDayAfterCode : null;
    }
}
