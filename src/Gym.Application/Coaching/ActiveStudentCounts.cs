using Gym.Application.Common;
using Gym.Domain.Coaching;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Coaching;

/// <summary>
/// How many active students a trainer has: the active ones of «شاگردان من» (BUSINESS_RULES.md §15
/// <i>«شاگردان من» in two parts</i>), so the number on the trainer's card, in «مربیان» and on the
/// public page is the one on the trainer's own home.
/// </summary>
internal static class ActiveStudentCounts
{
    public static Task<int> OfAsync(IAppDbContext db, Guid trainerId, DateOnly today, CancellationToken cancellationToken) =>
        Links(db, today).CountAsync(link => link.TrainerId == trainerId, cancellationToken);

    /// <summary>Every trainer who has at least one; a trainer who is not in it has none.</summary>
    public static Task<Dictionary<Guid, int>> PerTrainerAsync(IAppDbContext db, DateOnly today, CancellationToken cancellationToken) =>
        Links(db, today)
            .GroupBy(link => link.TrainerId)
            .Select(links => new { TrainerId = links.Key, Count = links.Count() })
            .ToDictionaryAsync(row => row.TrainerId, row => row.Count, cancellationToken);

    /// <summary>The coaching runs today, or the link has no period yet (one from before 15.7h).</summary>
    private static IQueryable<TrainerLink> Links(IAppDbContext db, DateOnly today) =>
        db.TrainerLinks.Where(link => link.EndedOn == null
            && (!db.CoachingPeriods.Any(period => period.LinkId == link.Id)
                || db.CoachingPeriods.Any(period => period.LinkId == link.Id && period.EndsOn >= today)));
}
