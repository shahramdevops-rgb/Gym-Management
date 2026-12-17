using Gym.Application.Common;
using Gym.Domain.Coaching;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Coaching;

/// <summary>
/// The card «شاگرد برتر ماه» on the member's home (BUSINESS_RULES.md §15 <i>The month's top
/// students</i>, task 15.7t): each month they were among a trainer's top three, told and not seen yet,
/// from the last <see cref="CoachingNews.ShownForDays"/> days, newest month first.
/// </summary>
/// <param name="Items">Empty when there is nothing to tell.</param>
public sealed record MyTopPlacesResponse(IReadOnlyList<MyTopPlaceResponse> Items)
{
    internal static async Task<MyTopPlacesResponse> ForMemberAsync(IAppDbContext db, Guid memberId, DateOnly today, CancellationToken cancellationToken)
    {
        var since = CoachingNews.FirstShownDay(today);

        var rows = await db.MonthlyTopStudents.AsNoTracking()
            .Where(row => row.MemberId == memberId && row.SeenAt == null && row.AnnouncedOn >= since)
            .Join(db.Trainers, row => row.TrainerId, trainer => trainer.Id, (row, trainer) => new { Row = row, trainer.FullName })
            .ToListAsync(cancellationToken);

        return new MyTopPlacesResponse(rows
            .OrderByDescending(item => item.Row.Year).ThenByDescending(item => item.Row.Month)
            .ThenBy(item => item.FullName, StringComparer.Ordinal)
            .Select(item => new MyTopPlaceResponse(item.Row.Id, item.Row.Year, item.Row.Month, item.Row.Place, item.Row.Percent, item.FullName))
            .ToList());
    }
}

/// <param name="Id">What «دیدم» sends back.</param>
/// <param name="Year">The Jalali year of the month.</param>
/// <param name="Month">The Jalali month, 1 to 12.</param>
/// <param name="Place">1 to 3.</param>
/// <param name="Percent">The share of sessions on time, in whole percents rounded down.</param>
/// <param name="TrainerName">The trainer whose students they were among: the one then, maybe not the one now.</param>
public sealed record MyTopPlaceResponse(Guid Id, int Year, int Month, int Place, int Percent, string TrainerName);
