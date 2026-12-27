using Gym.Application.Common;
using Gym.Application.Discounts;
using Gym.Application.Members;
using Gym.Domain.Notifications;
using Gym.Domain.Subscriptions;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Notifications.Broadcasts;

/// <summary>One member a broadcast goes to, as it stands now.</summary>
/// <param name="FirstName">What the message calls them (<see cref="SmsText.FirstName"/>).</param>
public sealed record BroadcastRecipient(Guid MemberId, string FullName, string PhoneNumber, string FirstName);

/// <summary>
/// The members of a broadcast's group (BUSINESS_RULES.md §10 <i>The broadcast</i>, task 10.13), read
/// as they stand now: by the page to count them, by the send to check the length, and by the job to
/// write their messages.
/// </summary>
/// <remarks>
/// <b>The query narrows, <see cref="SmsAudience"/> decides</b>, as for the daily kinds: the plans read
/// here are the ones that could put their member in the group, and the rule says which do.
/// </remarks>
public sealed class BroadcastRecipients(IAppDbContext db)
{
    /// <param name="discountCodeId">
    /// A code the message brings: whoever has used it already is left out, since it would refuse them.
    /// </param>
    /// <param name="withoutMessageOf">
    /// A broadcast whose recipients are left out: continuing it reaches only those it has not written to.
    /// </param>
    public async Task<List<BroadcastRecipient>> FindAsync(
        BroadcastGroup group, Guid? discountCodeId, DateOnly today, Guid? withoutMessageOf, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(group);

        // Site users are in no broadcast group (BUSINESS_RULES.md §16 Site users).
        var members = db.Members.AsNoTracking()
            .Where(member => member.IsActive)
            .Where(SiteUserRule.IsGymMember(db));
        if (group.MemberId is { } onlyMember)
        {
            members = members.Where(member => member.Id == onlyMember);
        }

        if (withoutMessageOf is { } broadcastId)
        {
            members = members.Where(member => !db.Notifications.Any(
                notification => notification.BroadcastId == broadcastId && notification.MemberId == member.Id));
        }

        if (discountCodeId is { } codeId)
        {
            var users = DiscountRules.UsersOf(db, codeId);
            members = members.Where(member => !users.Contains(member.Id));
        }

        var rows = await members
            .OrderBy(member => member.Id)
            .Select(member => new { member.Id, member.FullName, member.PhoneNumber })
            .ToListAsync(cancellationToken);

        var plans = PlansToAsk(group, today) is { } query
            ? (await query.ToListAsync(cancellationToken)).ToLookup(plan => plan.MemberId)
            : null;

        return rows
            .Where(row => SmsAudience.IsInBroadcastGroup(group, row.Id, memberIsActive: true, plans?[row.Id] ?? [], today))
            .Select(row => new BroadcastRecipient(row.Id, row.FullName, row.PhoneNumber, SmsText.FirstName(row.FullName)))
            .ToList();
    }

    /// <summary>The plans the group's rule looks at; <c>null</c> for a group that is not about plans.</summary>
    private IQueryable<Subscription>? PlansToAsk(BroadcastGroup group, DateOnly today)
    {
        var plans = db.Subscriptions.AsNoTracking().Where(plan => !plan.IsSingleSession && plan.CancelledAt == null);
        switch (group.Audience)
        {
            case BroadcastAudience.MembersWithUsablePlan:
                return plans.Where(plan => plan.FrozenSince == null
                    && plan.StartDate <= today && plan.EndDate >= today && plan.UsedSessions < plan.TotalSessions);

            case BroadcastAudience.PlanEnded:
                // An older one that is over says nothing: the latest decides. A frozen one keeps its member
                // out however old its dates are.
                var from = today.AddDays(-group.EndedWithinDays!.Value);

                return plans.Where(plan => plan.EndDate >= from || plan.FrozenSince != null);

            default:
                return null;
        }
    }

    /// <summary>The longest first name among them, which the 3-part limit is measured with.</summary>
    public static string LongestFirstName(IEnumerable<BroadcastRecipient> recipients)
    {
        ArgumentNullException.ThrowIfNull(recipients);

        return recipients.Select(recipient => recipient.FirstName).MaxBy(name => name.Length) ?? string.Empty;
    }
}
