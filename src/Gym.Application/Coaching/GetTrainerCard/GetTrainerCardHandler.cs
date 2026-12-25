using Gym.Application.Common;
using Gym.Application.Timetables;
using Gym.Application.Trainers;
using Gym.Domain.Common;
using Gym.Domain.Trainers;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Coaching.GetTrainerCard;

/// <summary>
/// One trainer's card for a member (BUSINESS_RULES.md §15 <i>A trainer's card</i>, task 14.1): what the
/// Owner wrote about them, and two things nobody types: the hours of their weekly pattern and how
/// many active students they have. Only someone who is a trainer now has a card.
/// </summary>
public sealed class GetTrainerCardHandler(IAppDbContext db, IGymCalendar calendar)
{
    public async Task<Result<TrainerCardResponse>> Handle(Guid siteAccountId, Guid trainerId, CancellationToken cancellationToken)
    {
        var member = await CoachingAccess.PickingMemberAsync(db, siteAccountId, cancellationToken);
        if (member.IsFailure)
        {
            return Result.Failure<TrainerCardResponse>(member.Error);
        }

        var trainer = await db.Trainers.AsNoTracking()
            .SingleOrDefaultAsync(
                row => row.Id == trainerId && row.Periods.Any(period => period.EndedOn == null), cancellationToken);
        if (trainer is null)
        {
            return Result.Failure<TrainerCardResponse>(TrainerErrors.NotFound);
        }

        var today = calendar.Today();

        var hours = await TrainerTimetable.WeeklyHoursAsync(db, trainerId, today, cancellationToken);

        return new TrainerCardResponse(
            trainer.Id,
            trainer.FullName,
            trainer.Title,
            trainer.Specialty,
            trainer.ExperienceYears,
            trainer.Certificates,
            TrainerPhotoResponse.From(trainer.Photo),
            [.. hours.Select(TrainerDayHoursResponse.From)],
            await ActiveStudentCounts.OfAsync(db, trainerId, today, cancellationToken));
    }
}
