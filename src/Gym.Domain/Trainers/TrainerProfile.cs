namespace Gym.Domain.Trainers;

/// <summary>
/// What the Owner tells the members about a trainer (BUSINESS_RULES.md §15 <i>A trainer's card</i>,
/// task 14.1): every part optional, and one left empty is not shown.
/// </summary>
/// <param name="Title">What they are at the gym, one line: «مربی کلیستنیکس».</param>
/// <param name="Specialty">What they are good at.</param>
/// <param name="ExperienceYears">Years of experience, a whole number.</param>
/// <param name="Certificates">Their certificates.</param>
public sealed record TrainerProfile(string? Title, string? Specialty, int? ExperienceYears, string? Certificates)
{
    public const int TitleMaxLength = 100;

    public const int SpecialtyMaxLength = 300;

    public const int CertificatesMaxLength = 500;

    public const int MinExperienceYears = 1;

    public const int MaxExperienceYears = 70;

    public static readonly TrainerProfile Empty = new(null, null, null, null);
}
