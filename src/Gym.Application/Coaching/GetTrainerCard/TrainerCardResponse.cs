using System.Text.Json.Serialization;

using Gym.Application.Trainers;
using Gym.Domain.Timetables;

namespace Gym.Application.Coaching.GetTrainerCard;

/// <summary>A trainer's card as a member sees it; what is <c>null</c> or empty is not shown.</summary>
/// <param name="Hours">The days the trainer has sessions, Saturday first; empty without a weekly pattern.</param>
/// <param name="ActiveStudents">As «شاگردان من (n)» on the trainer's own home.</param>
public sealed record TrainerCardResponse(
    Guid TrainerId,
    string FullName,
    string? Title,
    string? Specialty,
    int? ExperienceYears,
    string? Certificates,
    TrainerPhotoResponse? Photo,
    IReadOnlyList<TrainerDayHoursResponse> Hours,
    int ActiveStudents);

public sealed record TrainerDayHoursResponse(
    [property: JsonConverter(typeof(JsonStringEnumConverter<DayOfWeek>))] DayOfWeek Day,
    IReadOnlyList<TrainerHoursResponse> Stretches)
{
    public static TrainerDayHoursResponse From(DayHours day)
    {
        ArgumentNullException.ThrowIfNull(day);

        return new TrainerDayHoursResponse(
            day.Day, [.. day.Stretches.Select(stretch => new TrainerHoursResponse(stretch.Start, stretch.End))]);
    }
}

public sealed record TrainerHoursResponse(TimeOnly Start, TimeOnly End);
