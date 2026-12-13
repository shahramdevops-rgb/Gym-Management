using FluentValidation;

using Gym.Domain.Attendances;
using Gym.Domain.Common;

namespace Gym.Application.Attendances.LastEntry.UpdateLastEntry;

/// <summary>
/// The rule from <see cref="LastEntrySchedule.CheckTime"/> for each day, one check per error, so
/// each failure carries its own code and names its day for the form.
/// </summary>
public sealed class UpdateLastEntryValidator : AbstractValidator<UpdateLastEntryCommand>
{
    public UpdateLastEntryValidator()
    {
        ValidTime(RuleFor(command => command.Saturday));
        ValidTime(RuleFor(command => command.Sunday));
        ValidTime(RuleFor(command => command.Monday));
        ValidTime(RuleFor(command => command.Tuesday));
        ValidTime(RuleFor(command => command.Wednesday));
        ValidTime(RuleFor(command => command.Thursday));
        ValidTime(RuleFor(command => command.Friday));
    }

    private static void ValidTime(IRuleBuilderInitial<UpdateLastEntryCommand, TimeOnly?> rule) =>
        rule.Cascade(CascadeMode.Stop)
            .Must(time => Check(time) != LastEntryErrors.TimeOutOfRange)
            .WithErrorCode(LastEntryErrors.TimeOutOfRange.Code).WithMessage(LastEntryErrors.TimeOutOfRange.Description)
            .Must(time => Check(time) != LastEntryErrors.TimeNotOnStep)
            .WithErrorCode(LastEntryErrors.TimeNotOnStep.Code).WithMessage(LastEntryErrors.TimeNotOnStep.Description);

    /// <summary>An empty day is always valid: it has no limit.</summary>
    private static Error? Check(TimeOnly? time) =>
        time is { } given ? LastEntrySchedule.CheckTime(given) : null;
}
