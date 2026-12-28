using Gym.Domain.Notifications;

namespace Gym.Application.Notifications.Broadcasts;

/// <summary>A broadcast as the Owner has written it: what its preview and its send are both given.</summary>
public interface IBroadcastDraft
{
    /// <summary>The Owner's text, without the name or the opt-out line, which the system adds.</summary>
    string Text { get; }

    BroadcastAudience Audience { get; }

    /// <summary>For <see cref="BroadcastAudience.PlanEnded"/> only: how long ago the plan may have ended.</summary>
    int? EndedWithinDays { get; }

    /// <summary>For <see cref="BroadcastAudience.OneMember"/> only: that member.</summary>
    Guid? MemberId { get; }

    /// <summary>The discount code the text brings (roadmap 17.10); <c>null</c> without one.</summary>
    Guid? DiscountCodeId { get; }
}
