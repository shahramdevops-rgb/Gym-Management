using FluentValidation;

using Gym.Application.Members;
using Gym.Domain.Trainers;

namespace Gym.Application.Trainers.CreateTrainer;

public sealed class CreateTrainerValidator : AbstractValidator<CreateTrainerCommand>
{
    public CreateTrainerValidator()
    {
        RuleFor(command => command.FullName).ValidTrainerName();
        RuleFor(command => command.PhoneNumber).ValidPhoneInput();
        RuleFor(command => command.Title).ValidTrainerText(TrainerProfile.TitleMaxLength, TrainerErrors.TitleTooLong);
        RuleFor(command => command.Specialty).ValidTrainerText(TrainerProfile.SpecialtyMaxLength, TrainerErrors.SpecialtyTooLong);
        RuleFor(command => command.ExperienceYears).ValidExperienceYears();
        RuleFor(command => command.Certificates).ValidTrainerText(TrainerProfile.CertificatesMaxLength, TrainerErrors.CertificatesTooLong);
    }
}
