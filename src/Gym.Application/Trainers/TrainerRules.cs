using FluentValidation;

using Gym.Domain.Common;
using Gym.Domain.Trainers;

namespace Gym.Application.Trainers;

/// <summary>
/// The checks create and update share, with the entity's error codes. The phone is checked as a
/// member's is (<c>MemberRules.ValidPhoneInput</c>), and its format by the handler through
/// <c>IPhoneNormalizer</c>.
/// </summary>
public static class TrainerRules
{
    public static IRuleBuilderOptions<T, string> ValidTrainerName<T>(this IRuleBuilderInitial<T, string> rule) =>
        rule.Cascade(CascadeMode.Stop)
            .Must(name => !string.IsNullOrWhiteSpace(name))
            .WithErrorCode(TrainerErrors.FullNameRequired.Code).WithMessage(TrainerErrors.FullNameRequired.Description)
            .Must(name => name.Trim().Length <= Trainer.FullNameMaxLength)
            .WithErrorCode(TrainerErrors.FullNameTooLong.Code).WithMessage(TrainerErrors.FullNameTooLong.Description);

    /// <summary>One of the card's texts (task 14.1): optional, measured trimmed as the entity keeps it.</summary>
    public static IRuleBuilderOptions<T, string?> ValidTrainerText<T>(this IRuleBuilderInitial<T, string?> rule, int maxLength, Error tooLong)
    {
        ArgumentNullException.ThrowIfNull(tooLong);

        return rule
            .Must(text => text is null || text.Trim().Length <= maxLength)
            .WithErrorCode(tooLong.Code).WithMessage(tooLong.Description);
    }

    public static IRuleBuilderOptions<T, int?> ValidExperienceYears<T>(this IRuleBuilderInitial<T, int?> rule) =>
        rule.Must(years => years is null or (>= TrainerProfile.MinExperienceYears and <= TrainerProfile.MaxExperienceYears))
            .WithErrorCode(TrainerErrors.ExperienceYearsOutOfRange.Code).WithMessage(TrainerErrors.ExperienceYearsOutOfRange.Description);
}
