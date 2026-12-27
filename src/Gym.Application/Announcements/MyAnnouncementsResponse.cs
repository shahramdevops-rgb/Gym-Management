using System.Text.Json.Serialization;

using Gym.Application.Common;
using Gym.Application.Discounts;
using Gym.Domain.Announcements;
using Gym.Domain.Discounts;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Announcements;

/// <summary>«اعلان‌ها» in the member's app (BUSINESS_RULES.md §19), the newest first.</summary>
public sealed record MyAnnouncementsResponse(IReadOnlyList<MyAnnouncementResponse> Items)
{
    internal static async Task<MyAnnouncementsResponse> ForMemberAsync(
        IAppDbContext db, Guid memberId, IGymCalendar calendar, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var today = calendar.Today();
        var shown = await ShownAnnouncements.ToMemberAsync(db, memberId, today, cancellationToken);
        if (shown.Count == 0)
        {
            return new MyAnnouncementsResponse([]);
        }

        var ids = shown.ConvertAll(announcement => announcement.Id);
        var seen = await db.SeenAnnouncements
            .Where(row => row.MemberId == memberId && ids.Contains(row.AnnouncementId))
            .Select(row => row.AnnouncementId)
            .ToHashSetAsync(cancellationToken);
        var codes = await CodesAsync(db, shown, memberId, today, now, cancellationToken);

        return new MyAnnouncementsResponse(shown.ConvertAll(announcement => new MyAnnouncementResponse(
            announcement.Id,
            announcement.Title,
            announcement.Text,
            calendar.DayOf(announcement.CreatedAt),
            !seen.Contains(announcement.Id),
            announcement.DiscountCodeId is { } codeId ? codes[codeId] : null)));
    }

    private static async Task<Dictionary<Guid, MyAnnouncementCode>> CodesAsync(
        IAppDbContext db, List<Announcement> shown, Guid memberId, DateOnly today, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var codeIds = shown.Where(announcement => announcement.DiscountCodeId is not null)
            .Select(announcement => announcement.DiscountCodeId!.Value).Distinct().ToList();
        if (codeIds.Count == 0)
        {
            return [];
        }

        var codes = await db.DiscountCodes.AsNoTracking().Where(code => codeIds.Contains(code.Id)).ToListAsync(cancellationToken);
        var refusals = await DiscountRules.RefusalsAsync(db, codes, memberId, today, now, cancellationToken);

        return codes.ToDictionary(
            code => code.Id,
            code => new MyAnnouncementCode(
                code.Code, code.Kind, code.Value, code.LastDay, refusals.GetValueOrDefault(code.Id)?.Code));
    }
}

/// <param name="On">The day the gym wrote it.</param>
/// <param name="IsNew">Whether the member has not pressed «دیدم» under it.</param>
/// <param name="DiscountCode">The code it brings; <c>null</c> without one.</param>
public sealed record MyAnnouncementResponse(
    Guid Id, string Title, string Text, DateOnly On, bool IsNew, MyAnnouncementCode? DiscountCode);

/// <summary>The code an announcement brings, as it stands for this member (§3 <i>Discount codes</i>).</summary>
/// <param name="Value">A whole percentage, or an amount in Toman, by <see cref="Kind"/>.</param>
/// <param name="LastDay">The last day it may be used on.</param>
/// <param name="Refusal">
/// The code of the error using it would answer with, so the app says why in its place; <c>null</c> while
/// this member may use it.
/// </param>
public sealed record MyAnnouncementCode(
    string Code,
    [property: JsonConverter(typeof(JsonStringEnumConverter<DiscountKind>))] DiscountKind Kind,
    decimal Value,
    DateOnly LastDay,
    string? Refusal);
