namespace Gym.Application.Trainers.CreateTrainer;

/// <summary>A new trainer; everything after the phone is the card the members see (task 14.1), and optional.</summary>
public sealed record CreateTrainerCommand(
    string FullName,
    string PhoneNumber,
    string? Title = null,
    string? Specialty = null,
    int? ExperienceYears = null,
    string? Certificates = null);
