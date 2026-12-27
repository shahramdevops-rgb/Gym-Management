using System.Text.Json.Serialization;

using Gym.Domain.Announcements;

namespace Gym.Application.Announcements;

/// <summary>One of the Owner's announcements, with what became of it (BUSINESS_RULES.md §19).</summary>
/// <param name="EndedWithinDays">For «پلن تمام‌شده‌ها»: how long ago the plan may have ended.</param>
/// <param name="MemberId">For «یک عضو»: that member.</param>
/// <param name="LastDay">The last day it is shown.</param>
/// <param name="DiscountCode">The letters of the code it brings; <c>null</c> without one.</param>
/// <param name="State">Calculated for the gym's today; never stored.</param>
/// <param name="SeenCount">How many members have seen it.</param>
public sealed record AnnouncementResponse(
    Guid Id,
    string Title,
    string Text,
    [property: JsonConverter(typeof(JsonStringEnumConverter<AnnouncementAudience>))] AnnouncementAudience Audience,
    int? EndedWithinDays,
    Guid? MemberId,
    string? MemberFullName,
    DateOnly LastDay,
    string? DiscountCode,
    [property: JsonConverter(typeof(JsonStringEnumConverter<AnnouncementState>))] AnnouncementState State,
    int SeenCount,
    DateTimeOffset CreatedAt);

/// <summary>What the Owner's list says of an announcement: the first that applies wins, in this order.</summary>
public enum AnnouncementState
{
    TakenBack,
    Ended,
    Shown,
}
