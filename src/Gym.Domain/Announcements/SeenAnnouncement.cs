using Gym.Domain.Common;

namespace Gym.Domain.Announcements;

/// <summary>
/// That a member pressed «دیدم» under an announcement (BUSINESS_RULES.md §19). One row per
/// member and announcement, kept unique by the database; <see cref="Entity.CreatedAt"/> says when.
/// </summary>
public sealed class SeenAnnouncement : Entity
{
    // For EF Core.
    private SeenAnnouncement()
    {
    }

    public SeenAnnouncement(Guid announcementId, Guid memberId)
    {
        AnnouncementId = announcementId;
        MemberId = memberId;
    }

    public Guid AnnouncementId { get; private set; }

    public Guid MemberId { get; private set; }
}
