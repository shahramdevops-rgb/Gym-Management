using Gym.Application.Common;
using Gym.Domain.Bookings;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Bookings;

/// <summary>
/// Reading the students' picked programs and what the trainer's other actions do to one waiting
/// (BUSINESS_RULES.md §15 <i>The student picks their sessions</i>, task 15.6d). The callers save.
/// </summary>
internal static class ScheduleRequests
{
    /// <summary>The link's pick waiting for the trainer, tracked, with its sessions; <c>null</c> when none.</summary>
    public static Task<ScheduleRequest?> WaitingAsync(IAppDbContext db, Guid linkId, CancellationToken cancellationToken) =>
        db.ScheduleRequests
            .Include(request => request.Slots)
            .SingleOrDefaultAsync(request => request.LinkId == linkId && request.Status == ScheduleRequestStatus.Waiting, cancellationToken);

    /// <summary>The link's last pick, whatever became of it, read only; <c>null</c> when none.</summary>
    public static Task<ScheduleRequest?> LatestAsync(IAppDbContext db, Guid linkId, CancellationToken cancellationToken) =>
        db.ScheduleRequests.AsNoTracking()
            .Include(request => request.Slots)
            .Where(request => request.LinkId == linkId)
            .OrderByDescending(request => request.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

    /// <summary>
    /// The trainer's student's pick with that id, tracked, with its sessions, whatever became of it;
    /// <c>null</c> when it is another trainer's, or its member was deactivated at the desk since
    /// sending it: it is left out of «درخواست‌ها» and waits until the member is active again, as the
    /// other requests do.
    /// </summary>
    public static Task<ScheduleRequest?> OfTrainerAsync(IAppDbContext db, Guid trainerId, Guid requestId, CancellationToken cancellationToken) =>
        db.ScheduleRequests
            .Include(request => request.Slots)
            .SingleOrDefaultAsync(
                request => request.Id == requestId
                    && request.TrainerId == trainerId
                    && db.Members.Any(member => member.Id == request.MemberId && member.IsActive),
                cancellationToken);

    /// <summary>Closes the link's waiting pick, if any, as <paramref name="outcome"/>.</summary>
    public static async Task CloseWaitingAsync(IAppDbContext db, Guid linkId, ScheduleRequestStatus outcome, CancellationToken cancellationToken)
    {
        var waiting = await WaitingAsync(db, linkId, cancellationToken);
        waiting?.CloseAs(outcome);
    }

    /// <summary>Ending the coaching closes the waiting pick, however it ended, as it closes a «درخواست تمدید».</summary>
    public static async Task CloseForEndedLinksAsync(IAppDbContext db, IReadOnlyCollection<Guid> linkIds, CancellationToken cancellationToken)
    {
        if (linkIds.Count == 0)
        {
            return;
        }

        var waiting = await db.ScheduleRequests
            .Where(request => linkIds.Contains(request.LinkId) && request.Status == ScheduleRequestStatus.Waiting)
            .ToListAsync(cancellationToken);
        foreach (var request in waiting)
        {
            request.CloseAs(ScheduleRequestStatus.LinkEnded);
        }
    }
}
