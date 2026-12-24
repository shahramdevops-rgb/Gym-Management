using FluentValidation;

using Gym.Application.Members;
using Gym.Domain.Trainers;

namespace Gym.Application.Trainers.UpdateTrainer;

public sealed class UpdateTrainerValidator : AbstractValidator<UpdateTrainerCommand>
{
    public UpdateTrainerValidator()
    {
        RuleFor(command => command.FullName).ValidTrainerName();
        RuleFor(command => command.PhoneNumber).ValidPhoneInput();
        RuleFor(command => command.Title).ValidTrainerText(TrainerProfile.TitleMaxLength, TrainerErrors.TitleTooLong);
        RuleFor(command => command.Specialty).ValidTrainerText(TrainerProfile.SpecialtyMaxLength, TrainerErrors.SpecialtyTooLong);
        RuleFor(command => command.ExperienceYears).ValidExperienceYears();
        RuleFor(command => command.Certificates).ValidTrainerText(TrainerProfile.CertificatesMaxLength, TrainerErrors.CertificatesTooLong);
    }
}
