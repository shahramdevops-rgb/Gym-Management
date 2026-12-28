namespace Gym.Domain.Notifications;

/// <summary>Who a broadcast goes to, chosen by the Owner each time (BUSINESS_RULES.md §10 <i>The broadcast</i>).</summary>
public enum BroadcastAudience
{
    /// <summary>«همه اعضای فعال»: every active member.</summary>
    ActiveMembers,

    /// <summary>«اعضای دارای پلن»: every active member with a plan usable today (§4 <c>Active</c>).</summary>
    MembersWithUsablePlan,

    /// <summary>
    /// «پلن تمام‌شده‌ها»: every active member whose plan is over and who has none after it, counted in days
    /// as an announcement's group is (§19, roadmap 17.10).
    /// </summary>
    PlanEnded,

    /// <summary>«یک عضو»: the one member chosen (roadmap 17.10).</summary>
    OneMember,
}
