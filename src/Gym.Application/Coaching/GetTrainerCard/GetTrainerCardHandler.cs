using Gym.Application.Common;
using Gym.Application.Timetables;
using Gym.Application.Trainers;
using Gym.Domain.Common;
using Gym.Domain.Timetables;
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

        // The pattern in force; for a trainer whose first one has not started yet, that first one.
        var patterns = await TrainerTimetable.PatternsFromAsync(db, trainerId, today, cancellationToken);
        var pattern = patterns.MinBy(row => row.StartsOn);
        var hours = pattern is null ? [] : WeeklyHours.Of(pattern.Sessions.Select(session => session.ToWeekly()));

        return new TrainerCardResponse(
            trainer.Id,
            trainer.FullName,
            trainer.Title,
            trainer.Specialty,
            trainer.ExperienceYears,
            trainer.Certificates,
            TrainerPhotoResponse.From(trainer.Photo),
            [.. hours.Select(TrainerDayHoursResponse.From)],
            await ActiveStudentsAsync(trainerId, today, cancellationToken));
    }

    /// <summary>
    /// The active ones of «شاگردان من» (§15 <i>«شاگردان من» in two parts</i>), so the number is the one on
    /// the trainer's own home: the coaching runs, or the link has no period yet.
    /// </summary>
    private Task<int> ActiveStudentsAsync(Guid trainerId, DateOnly today, CancellationToken cancellationToken) =>
        db.TrainerLinks.CountAsync(
            link => link.TrainerId == trainerId
                && link.EndedOn == null
                && (!db.CoachingPeriods.Any(period => period.LinkId == link.Id)
                    || db.CoachingPeriods.Any(period => period.LinkId == link.Id && period.EndsOn >= today)),
            cancellationToken);
}
