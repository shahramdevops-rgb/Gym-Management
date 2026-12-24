namespace Gym.Application.Coaching.ListTrainerChoices;

/// <summary>A trainer on the member's list, to pick; the rest is on their card (<c>GetTrainerCard</c>).</summary>
public sealed record TrainerChoiceResponse(Guid TrainerId, string FullName, string? Title, int? ExperienceYears, Guid? PhotoId);
