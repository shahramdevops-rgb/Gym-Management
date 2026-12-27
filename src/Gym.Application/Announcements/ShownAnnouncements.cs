using Gym.Application.Common;
using Gym.Application.Members;
using Gym.Domain.Announcements;
using Gym.Domain.Subscriptions;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Announcements;

/// <summary>
/// The announcements a member's app shows today (BUSINESS_RULES.md §19), worked out as it is opened: the
/// one place that says so, for reading them and for «seen».
/// </summary>
internal static class ShownAnnouncements
{
    /// <summary>More than the gym ever has at once; the newest are kept.</summary>
    private const int MaxShown = 50;

    /// <summary>The newest first.</summary>
    /// <param name="memberId">An active member (<see cref="Coaching.CoachingAccess"/> asks that).</param>
    public static async Task<List<Announcement>> ToMemberAsync(
        IAppDbContext db, Guid memberId, DateOnly today, CancellationToken cancellationToken)
    {
        // The query narrows, the announcement decides, as for the SMS groups. The two conditions about the
        // day are IsShownOn's, so that what is over is not read at all.
        var running = await db.Announcements.AsNoTracking()
            .Where(announcement => announcement.TakenBackAt == null && announcement.LastDay >= today
                && (announcement.MemberId == null || announcement.MemberId == memberId))
            .OrderByDescending(announcement => announcement.CreatedAt)
            .ThenByDescending(announcement => announcement.Id)
            .ToListAsync(cancellationToken);
        if (running.Count == 0)
        {
            return [];
        }

        var recipient = await RecipientAsync(db, memberId, today, cancellationToken);

        return running.Where(announcement => announcement.IsFor(recipient, today)).Take(MaxShown).ToList();
    }

    private static async Task<AnnouncementRecipient> RecipientAsync(
        IAppDbContext db, Guid memberId, DateOnly today, CancellationToken cancellationToken)
    {
        var isGymMember = await db.Members
            .Where(member => member.Id == memberId)
            .AnyAsync(SiteUserRule.IsGymMember(db), cancellationToken);
        var plans = await db.Subscriptions.AsNoTracking()
            .Where(subscription => subscription.MemberId == memberId)
            .ToListAsync(cancellationToken);

        return new AnnouncementRecipient(memberId, isGymMember, SubscriptionSchedule.PlansOverSince(today, plans));
    }
}
