using System.Text.Json.Serialization;

using Gym.Domain.Notifications;

namespace Gym.Application.Notifications.Broadcasts.SendBroadcast;

/// <summary>The Owner confirmed the broadcast (task 10.13): the same text and group the preview was given.</summary>
public sealed record SendBroadcastCommand(
    string Text,
    [property: JsonConverter(typeof(JsonStringEnumConverter<BroadcastAudience>))] BroadcastAudience Audience,
    int? EndedWithinDays = null,
    Guid? MemberId = null,
    Guid? DiscountCodeId = null) : IBroadcastDraft;
