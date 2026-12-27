namespace Gym.Application.Announcements.SeeMyAnnouncements;

/// <summary>
/// The announcements under whose «دیدم» the member pressed; the others stay new. An id that is not shown to
/// the member is passed over.
/// </summary>
public sealed record SeeMyAnnouncementsCommand(IReadOnlyList<Guid>? Ids);
