namespace Gym.Application.Announcements;

/// <summary>The database's names for the rules of an announcement (BUSINESS_RULES.md §19).</summary>
public static class AnnouncementConstraints
{
    /// <summary>A member has seen an announcement once.</summary>
    public const string SeenOncePerMember = "ix_seen_announcements_announcement_member";
}
