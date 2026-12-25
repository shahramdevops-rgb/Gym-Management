using Gym.Application.Coaching.GetTrainerCard;
using Gym.Application.Trainers;

namespace Gym.Application.Coaching.GetPublicTrainers;

/// <summary>
/// A trainer's card on the gym's public page, for anyone (BUSINESS_RULES.md §15 <i>A trainer's
/// card</i>); what is <c>null</c> or empty is not shown.
/// </summary>
/// <remarks>
/// Not the app's <see cref="TrainerCardResponse"/>, though it says the same today: a field added there
/// for the members, or to the panel's <see cref="TrainerResponse"/>, which holds the phone, never
/// reaches the public address by itself.
/// </remarks>
/// <param name="TrainerId">For «انتخاب این مربی», which opens this trainer's page in the app.</param>
/// <param name="Photo">Always there: a trainer without one is not on the public page.</param>
/// <param name="Hours">The days the trainer has sessions, Saturday first; empty without a weekly pattern.</param>
/// <param name="ActiveStudents">As «شاگردان من (n)» on the trainer's own home.</param>
public sealed record PublicTrainerResponse(
    Guid TrainerId,
    string FullName,
    string? Title,
    string? Specialty,
    int? ExperienceYears,
    string? Certificates,
    TrainerPhotoResponse Photo,
    IReadOnlyList<TrainerDayHoursResponse> Hours,
    int ActiveStudents);
