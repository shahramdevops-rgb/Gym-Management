using Gym.Application.Common;
using Gym.Domain.Bookings;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Bookings;

/// <summary>
/// Reading the places the picks waiting for a trainer hold, for <see cref="BookingRules.WaitingPlaces"/>
/// (BUSINESS_RULES.md §15 <i>The student picks their sessions</i>, task 15.6g). Every count of a
/// session's room reads them beside <see cref="BookedPlaces"/>.
/// </summary>
internal static class WaitingPlaces
{
    /// <summary>The places held in the trainer's sessions from <paramref name="from"/> to <paramref name="to"/>.</summary>
    /// <param name="places">The trainer's places over the same dates (<see cref="BookedPlaces.OfTrainerAsync"/>).</param>
    /// <param name="confirming">
    /// The pick being confirmed: only those sent before it are counted. More picks than room can wait
    /// together (a capacity lowered since, a period renewed), and if each held its place against the
    /// other the trainer could confirm neither; the first sent has the place.
    /// </param>
    /// <remarks>
    /// The pick of a member the desk has deactivated holds nothing: it is left out of the trainer's
    /// «درخواست‌ها», who could not free its places (accepted by the developer, 1405/10/04).
    /// </remarks>
    public static async Task<IReadOnlyList<WaitingPlace>> OfTrainerAsync(
        IAppDbContext db,
        Guid trainerId,
        DateOnly from,
        DateOnly to,
        IReadOnlyList<BookedPlace> places,
        DateOnly today,
        TimeOnly timeOfDay,
        CancellationToken cancellationToken,
        ScheduleRequest? confirming = null)
    {
        var waiting = db.ScheduleRequests.AsNoTracking()
            .Include(request => request.Slots)
            .Where(request => request.TrainerId == trainerId && request.Status == ScheduleRequestStatus.Waiting)
            .Where(request => db.Members.Any(member => member.Id == request.MemberId && member.IsActive));
        if (confirming is not null)
        {
            waiting = waiting.Where(request => request.CreatedAt < confirming.CreatedAt);
        }

        var requests = await waiting.ToListAsync(cancellationToken);
        if (requests.Count == 0)
        {
            return [];
        }

        var linkIds = requests.Select(request => request.LinkId).ToList();
        var periodEnds = await db.CoachingPeriods
            .Where(period => linkIds.Contains(period.LinkId))
            .GroupBy(period => period.LinkId)
            .Select(periods => new { LinkId = periods.Key, EndsOn = periods.Max(period => period.EndsOn) })
            .ToDictionaryAsync(period => period.LinkId, period => period.EndsOn, cancellationToken);

        // A pick needs a coaching period to be sent, so every link here has one.
        var picks = requests.Select(request => new WaitingPick(request.MemberId, periodEnds[request.LinkId], request.WeeklySlots()));

        return BookingRules.WaitingPlaces(from, to, picks, places, today, timeOfDay);
    }
}
