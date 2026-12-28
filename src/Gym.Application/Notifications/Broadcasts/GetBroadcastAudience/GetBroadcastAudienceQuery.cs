using Gym.Domain.Notifications;

namespace Gym.Application.Notifications.Broadcasts.GetBroadcastAudience;

/// <summary>Bound from the query string: one group, with what it needs (<see cref="BroadcastGroup"/>).</summary>
/// <param name="Audience">Required; left out, the answer says so with its own error.</param>
/// <param name="DiscountCodeId">A code the message will bring: whoever has used it is not counted.</param>
public sealed record GetBroadcastAudienceQuery(
    BroadcastAudience? Audience = null, int? EndedWithinDays = null, Guid? MemberId = null, Guid? DiscountCodeId = null);
