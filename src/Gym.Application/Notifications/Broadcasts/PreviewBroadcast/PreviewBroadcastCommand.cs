using System.Text.Json.Serialization;

using Gym.Domain.Notifications;

namespace Gym.Application.Notifications.Broadcasts.PreviewBroadcast;

/// <summary>The broadcast as the Owner has written it, before the confirmation (task 10.13).</summary>
public sealed record PreviewBroadcastCommand(
    string Text,
    [property: JsonConverter(typeof(JsonStringEnumConverter<BroadcastAudience>))] BroadcastAudience Audience,
    int? EndedWithinDays = null,
    Guid? MemberId = null,
    Guid? DiscountCodeId = null) : IBroadcastDraft;
