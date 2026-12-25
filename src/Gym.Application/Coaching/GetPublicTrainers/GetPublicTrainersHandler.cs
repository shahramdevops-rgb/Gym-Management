using Gym.Application.Coaching.GetTrainerCard;
using Gym.Application.Common;
using Gym.Application.Timetables;
using Gym.Application.Trainers;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Coaching.GetPublicTrainers;

/// <summary>
/// The trainers on the gym's public page (BUSINESS_RULES.md §15 <i>A trainer's card</i>, task 14.1):
/// whoever is a trainer now and has a photo, by name as in the app. A photo is what puts a trainer
/// there, so the Owner can add one in «مربیان» before the public sees them.
/// </summary>
public sealed class GetPublicTrainersHandler(IAppDbContext db, IGymCalendar calendar)
{
    public async Task<IReadOnlyList<PublicTrainerResponse>> Handle(CancellationToken cancellationToken)
    {
        var trainers = await db.Trainers.AsNoTracking()
            .Where(trainer => trainer.PhotoId != null && trainer.Periods.Any(period => period.EndedOn == null))
            .OrderBy(trainer => trainer.FullName)
            .ToListAsync(cancellationToken);

        var today = calendar.Today();
        var activeStudents = await ActiveStudentCounts.PerTrainerAsync(db, today, cancellationToken);

        // The hours are read one trainer at a time: a gym has a handful, and each one's pattern in
        // force is a question of its own (TrainerTimetable).
        var cards = new List<PublicTrainerResponse>(trainers.Count);
        foreach (var trainer in trainers)
        {
            var hours = await TrainerTimetable.WeeklyHoursAsync(db, trainer.Id, today, cancellationToken);
            cards.Add(new PublicTrainerResponse(
                trainer.Id,
                trainer.FullName,
                trainer.Title,
                trainer.Specialty,
                trainer.ExperienceYears,
                trainer.Certificates,
                TrainerPhotoResponse.From(trainer.Photo)!,
                [.. hours.Select(TrainerDayHoursResponse.From)],
                activeStudents.GetValueOrDefault(trainer.Id)));
        }

        return cards;
    }
}
