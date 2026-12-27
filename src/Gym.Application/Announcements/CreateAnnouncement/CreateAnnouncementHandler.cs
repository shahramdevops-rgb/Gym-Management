using Gym.Application.Common;
using Gym.Domain.Announcements;
using Gym.Domain.Common;
using Gym.Domain.Discounts;
using Gym.Domain.Members;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Announcements.CreateAnnouncement;

/// <summary>The Owner tells the members something in their app (BUSINESS_RULES.md §19).</summary>
public sealed class CreateAnnouncementHandler(IAppDbContext db, IGymCalendar calendar)
{
    public async Task<Result<AnnouncementResponse>> Handle(CreateAnnouncementCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        DiscountCode? code = null;
        if (command.DiscountCodeId is { } codeId)
        {
            code = await db.DiscountCodes.AsNoTracking().SingleOrDefaultAsync(row => row.Id == codeId, cancellationToken);
            if (code is null)
            {
                return Result.Failure<AnnouncementResponse>(DiscountErrors.CodeNotFound);
            }
        }

        var today = calendar.Today();
        var created = Announcement.Create(
            command.Title, command.Text, command.Audience, command.EndedWithinDays, command.MemberId, command.LastDay, code, today);
        if (created.IsFailure)
        {
            return Result.Failure<AnnouncementResponse>(created.Error);
        }

        var announcement = created.Value;
        if (announcement.MemberId is { } memberId && await MemberErrorAsync(memberId, cancellationToken) is { } error)
        {
            return Result.Failure<AnnouncementResponse>(error);
        }

        db.Announcements.Add(announcement);
        await db.SaveChangesAsync(cancellationToken);

        return (await AnnouncementReader.ReadAsync(
            db, db.Announcements.AsNoTracking().Where(row => row.Id == announcement.Id), today, cancellationToken)).Single();
    }

    /// <summary>The one member it is for must be there, and active: a deactivated one sees only the notice (§15).</summary>
    private async Task<Error?> MemberErrorAsync(Guid memberId, CancellationToken cancellationToken)
    {
        var isActive = await db.Members
            .Where(member => member.Id == memberId)
            .Select(member => (bool?)member.IsActive)
            .SingleOrDefaultAsync(cancellationToken);

        return isActive switch
        {
            null => MemberErrors.NotFound,
            false => MemberErrors.Inactive,
            true => null,
        };
    }
}
