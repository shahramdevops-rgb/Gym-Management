namespace Gym.Domain.Announcements;

/// <summary>What of a member decides which announcements are for them, as it stands today (BUSINESS_RULES.md §19).</summary>
/// <param name="IsGymMember">Not a site user (§16 <i>Site users</i>), who is in no group.</param>
/// <param name="PlansOverSince">
/// The day their plans were over (<see cref="Subscriptions.SubscriptionSchedule.PlansOverSince"/>);
/// <c>null</c> while they have one, or never had one.
/// </param>
public sealed record AnnouncementRecipient(Guid MemberId, bool IsGymMember, DateOnly? PlansOverSince);
