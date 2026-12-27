using FluentValidation;

using Gym.Domain.Discounts;

namespace Gym.Application.Discounts.CreateDiscountCode;

/// <summary>The same limits <see cref="DiscountCode.Create"/> enforces, checked first so the form hears about each field.</summary>
public sealed class CreateDiscountCodeValidator : AbstractValidator<CreateDiscountCodeCommand>
{
    public CreateDiscountCodeValidator()
    {
        RuleFor(command => command.Code)
            .Must(code => code is not null && DiscountCode.IsValidCode(DiscountCode.Normalize(code)))
            .WithErrorCode(DiscountErrors.CodeInvalid.Code)
            .WithMessage(DiscountErrors.CodeInvalid.Description);

        RuleFor(command => command.Kind)
            .IsInEnum()
            .WithErrorCode(DiscountErrors.KindInvalid.Code)
            .WithMessage(DiscountErrors.KindInvalid.Description);

        RuleFor(command => command.Value)
            .Must(DiscountCode.IsValidPercent)
            .When(command => command.Kind == DiscountKind.Percent)
            .WithErrorCode(DiscountErrors.PercentInvalid.Code)
            .WithMessage(DiscountErrors.PercentInvalid.Description);

        RuleFor(command => command.Value)
            .Must(DiscountCode.IsValidAmount)
            .When(command => command.Kind == DiscountKind.Amount)
            .WithErrorCode(DiscountErrors.AmountInvalid.Code)
            .WithMessage(DiscountErrors.AmountInvalid.Description);

        RuleFor(command => command.MaxUses)
            .Must(uses => uses is null or (>= 1 and <= DiscountCode.MaxMaxUses))
            .WithErrorCode(DiscountErrors.MaxUsesInvalid.Code)
            .WithMessage(DiscountErrors.MaxUsesInvalid.Description);
    }
}
