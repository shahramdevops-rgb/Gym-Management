using Gym.Domain.Announcements;
using Gym.Domain.Common;

namespace Gym.Domain.Notifications;

/// <summary>
/// The members a broadcast goes to (BUSINESS_RULES.md §10 <i>The broadcast</i>): which group, and the one
/// thing two of them need besides, so none of them can be asked about without it.
/// </summary>
public sealed record BroadcastGroup
{
    /// <summary>The same bounds as an announcement's group of the same name (§19).</summary>
    public const int MinEndedWithinDays = Announcement.MinEndedWithinDays;

    public const int MaxEndedWithinDays = Announcement.MaxEndedWithinDays;

    public static readonly BroadcastGroup ActiveMembers = new(BroadcastAudience.ActiveMembers, null, null);

    public static readonly BroadcastGroup MembersWithUsablePlan = new(BroadcastAudience.MembersWithUsablePlan, null, null);

    private BroadcastGroup(BroadcastAudience audience, int? endedWithinDays, Guid? memberId)
    {
        Audience = audience;
        EndedWithinDays = endedWithinDays;
        MemberId = memberId;
    }

    public BroadcastAudience Audience { get; }

    /// <summary>How long ago a plan may have ended; set exactly for <see cref="BroadcastAudience.PlanEnded"/>.</summary>
    public int? EndedWithinDays { get; }

    /// <summary>The one member; set exactly for <see cref="BroadcastAudience.OneMember"/>.</summary>
    public Guid? MemberId { get; }

    /// <param name="endedWithinDays">Read only for <see cref="BroadcastAudience.PlanEnded"/>.</param>
    /// <param name="memberId">Read only for <see cref="BroadcastAudience.OneMember"/>.</param>
    public static Result<BroadcastGroup> Create(BroadcastAudience audience, int? endedWithinDays = null, Guid? memberId = null) =>
        audience switch
        {
            BroadcastAudience.ActiveMembers => ActiveMembers,
            BroadcastAudience.MembersWithUsablePlan => MembersWithUsablePlan,
            BroadcastAudience.PlanEnded => endedWithinDays is >= MinEndedWithinDays and <= MaxEndedWithinDays
                ? new BroadcastGroup(audience, endedWithinDays, null)
                : Result.Failure<BroadcastGroup>(SmsBroadcastErrors.EndedWithinDaysInvalid),
            BroadcastAudience.OneMember => memberId is not null
                ? new BroadcastGroup(audience, null, memberId)
                : Result.Failure<BroadcastGroup>(SmsBroadcastErrors.MemberRequired),
            _ => Result.Failure<BroadcastGroup>(SmsBroadcastErrors.UnknownAudience),
        };
}
