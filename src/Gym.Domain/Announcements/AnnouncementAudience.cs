namespace Gym.Domain.Announcements;

/// <summary>
/// Who an announcement is for, chosen by the Owner each time (BUSINESS_RULES.md §19). Zero names nobody, so a
/// request that leaves it out is refused rather than told to every member.
/// </summary>
public enum AnnouncementAudience
{
    /// <summary>«همهٔ اعضای فعال»: every active member.</summary>
    ActiveMembers = 1,

    /// <summary>«پلن تمام‌شده‌ها»: those whose plan was over in the last so many days, with none after it.</summary>
    PlanEnded,

    /// <summary>«یک عضو»: the one member chosen.</summary>
    OneMember,
}
