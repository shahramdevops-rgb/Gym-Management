using FluentValidation;

using Gym.Domain.Common;
using Gym.Domain.Payments;

namespace Gym.Application.Payments;

/// <summary>
/// The field checks the register-payment and register-refund commands share, with the entity's
/// error codes, so the form gets a message per field before anything touches the database.
/// </summary>
public static class PaymentRules
{
    /// <summary>One check per error, so each failure carries its own code for the form.</summary>
    public static IRuleBuilderOptions<T, decimal> ValidAmount<T>(this IRuleBuilderInitial<T, decimal> rule) =>
        rule.Cascade(CascadeMode.Stop)
            .Must(amount => Payment.CheckAmount(amount) != PaymentErrors.AmountNotPositive)
            .WithErrorCode(PaymentErrors.AmountNotPositive.Code).WithMessage(PaymentErrors.AmountNotPositive.Description)
            .Must(amount => Payment.CheckAmount(amount) != PaymentErrors.AmountTooLarge)
            .WithErrorCode(PaymentErrors.AmountTooLarge.Code).WithMessage(PaymentErrors.AmountTooLarge.Description)
            .Must(amount => Payment.CheckAmount(amount) != PaymentErrors.AmountTooManyDecimals)
            .WithErrorCode(PaymentErrors.AmountTooManyDecimals.Code).WithMessage(PaymentErrors.AmountTooManyDecimals.Description);

    /// <summary>
    /// The same checks for an amount that may be left empty, such as a limit not chosen yet.
    /// </summary>
    public static IRuleBuilderOptions<T, decimal?> ValidOptionalAmount<T>(this IRuleBuilderInitial<T, decimal?> rule) =>
        rule.Cascade(CascadeMode.Stop)
            .Must(amount => Check(amount) != PaymentErrors.AmountNotPositive)
            .WithErrorCode(PaymentErrors.AmountNotPositive.Code).WithMessage(PaymentErrors.AmountNotPositive.Description)
            .Must(amount => Check(amount) != PaymentErrors.AmountTooLarge)
            .WithErrorCode(PaymentErrors.AmountTooLarge.Code).WithMessage(PaymentErrors.AmountTooLarge.Description)
            .Must(amount => Check(amount) != PaymentErrors.AmountTooManyDecimals)
            .WithErrorCode(PaymentErrors.AmountTooManyDecimals.Code).WithMessage(PaymentErrors.AmountTooManyDecimals.Description);

    /// <summary>
    /// How the desk may take the money of a member's item: its three methods, or the member's wallet.
    /// The handler asks <see cref="WalletSpending"/> whether the wallet may pay for it and holds enough
    /// (§18). «درگاه» is not one of them: only the gateway's verified payment is written with it (§17).
    /// </summary>
    public static IRuleBuilderOptions<T, PaymentMethod> ValidMethod<T>(this IRuleBuilderInitial<T, PaymentMethod> rule) =>
        rule.Must(method => Enum.IsDefined(method) && method != PaymentMethod.Online)
            .WithErrorCode(PaymentErrors.MethodInvalid.Code).WithMessage(PaymentErrors.MethodInvalid.Description);

    /// <summary>
    /// The three methods by which money itself arrives at the desk or leaves it, so neither «درگاه» nor
    /// the wallet: what a guest pays, who has none, and what is put on a wallet or given back from it.
    /// </summary>
    public static IRuleBuilderOptions<T, PaymentMethod> ValidMoneyMethod<T>(this IRuleBuilderInitial<T, PaymentMethod> rule) =>
        rule.Must(method => Enum.IsDefined(method) && method is not (PaymentMethod.Wallet or PaymentMethod.Online))
            .WithErrorCode(PaymentErrors.MethodInvalid.Code).WithMessage(PaymentErrors.MethodInvalid.Description);

    public static IRuleBuilderOptions<T, string?> ValidReferenceNumber<T>(this IRuleBuilderInitial<T, string?> rule) =>
        rule.MaximumLength(Payment.ReferenceNumberMaxLength)
            .WithErrorCode(PaymentErrors.ReferenceNumberTooLong.Code).WithMessage(PaymentErrors.ReferenceNumberTooLong.Description);

    public static IRuleBuilderOptions<T, string> ValidRefundReason<T>(this IRuleBuilderInitial<T, string> rule) =>
        rule.Cascade(CascadeMode.Stop)
            .NotEmpty()
            .WithErrorCode(PaymentErrors.RefundReasonRequired.Code).WithMessage(PaymentErrors.RefundReasonRequired.Description)
            .MaximumLength(Payment.ReasonMaxLength)
            .WithErrorCode(PaymentErrors.RefundReasonTooLong.Code).WithMessage(PaymentErrors.RefundReasonTooLong.Description);

    private static Error? Check(decimal? amount) => amount is { } given ? Payment.CheckAmount(given) : null;
}
