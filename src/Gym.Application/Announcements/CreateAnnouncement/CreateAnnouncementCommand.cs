using System.Text.Json.Serialization;

using Gym.Domain.Announcements;

namespace Gym.Application.Announcements.CreateAnnouncement;

/// <param name="LastDay">The last day it is shown (BUSINESS_RULES.md §19).</param>
/// <param name="EndedWithinDays">For <see cref="AnnouncementAudience.PlanEnded"/> only: how long ago the plan may have ended.</param>
/// <param name="MemberId">For <see cref="AnnouncementAudience.OneMember"/> only: that member.</param>
/// <param name="DiscountCodeId">The discount code it brings; <c>null</c> without one.</param>
public sealed record CreateAnnouncementCommand(
    string Title,
    string Text,
    [property: JsonConverter(typeof(JsonStringEnumConverter<AnnouncementAudience>))] AnnouncementAudience Audience,
    DateOnly LastDay,
    int? EndedWithinDays = null,
    Guid? MemberId = null,
    Guid? DiscountCodeId = null);
