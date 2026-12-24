namespace Gym.Application.Trainers.UpdateTrainer;

/// <param name="Version">The <c>version</c> from the trainer as it was read before editing.</param>
/// <remarks>The card's texts (task 14.1) are replaced whole: one left out is cleared, as the form left it empty.</remarks>
public sealed record UpdateTrainerCommand(
    string FullName,
    string PhoneNumber,
    uint Version,
    string? Title = null,
    string? Specialty = null,
    int? ExperienceYears = null,
    string? Certificates = null);
