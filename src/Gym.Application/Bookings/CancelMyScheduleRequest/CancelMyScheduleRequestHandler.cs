using Gym.Application.Coaching;
using Gym.Application.Common;
using Gym.Domain.Bookings;
using Gym.Domain.Common;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Bookings.CancelMyScheduleRequest;

/// <summary>
/// «لغو درخواست»: the student takes back the program they picked, while it waits for the trainer
/// (BUSINESS_RULES.md §15 <i>The student picks their sessions</i>, task 15.6d). Their program now is
/// left as it is.
/// </summary>
public sealed class CancelMyScheduleRequestHandler(IAppDbContext db, IGymCalendar calendar)
{
    public async Task<Result<MySessionsResponse>> Handle(Guid siteAccountId, CancellationToken cancellationToken)
    {
        var member = await CoachingAccess.MemberAsync(db, siteAccountId, cancellationToken);
        if (member.IsFailure)
        {
            return Result.Failure<MySessionsResponse>(member.Error);
        }

        var memberId = member.Value.Id;
        await using (var transaction = await db.BeginTransactionAsync(cancellationToken))
        {
            await db.LockCoachingAsync(cancellationToken);

            var linkId = await db.TrainerLinks
                .Where(row => row.MemberId == memberId && row.EndedOn == null)
                .Select(row => (Guid?)row.Id)
                .SingleOrDefaultAsync(cancellationToken);
            var waiting = linkId is { } id ? await ScheduleRequests.WaitingAsync(db, id, cancellationToken) : null;
            if (waiting is null)
            {
                return Result.Failure<MySessionsResponse>(BookingErrors.NoScheduleRequest);
            }

            waiting.Cancel();
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return await MySessionsResponse.ForAsync(db, memberId, calendar.Today(), calendar.TimeOfDay(), cancellationToken);
    }
}
