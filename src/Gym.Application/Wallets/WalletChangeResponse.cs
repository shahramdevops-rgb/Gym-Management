using System.Text.Json.Serialization;

using Gym.Domain.Payments;

namespace Gym.Application.Wallets;

/// <summary>A charge or a withdrawal that was just written, and what the wallet holds after it.</summary>
/// <param name="PaymentId">The row in the payments, as «پرداخت‌ها» lists it.</param>
/// <param name="Balance">What is on the wallet now.</param>
/// <param name="SettledDebt">
/// What a charge paid at once of the member's debts (BUSINESS_RULES.md §18 <i>By itself</i>); zero for a
/// withdrawal.
/// </param>
public sealed record WalletChangeResponse(
    Guid PaymentId,
    decimal Amount,
    [property: JsonConverter(typeof(JsonStringEnumConverter<PaymentMethod>))] PaymentMethod Method,
    string? ReferenceNumber,
    DateTimeOffset PaidAt,
    decimal Balance,
    decimal SettledDebt)
{
    public static WalletChangeResponse From(Payment payment, decimal balance, decimal settledDebt = 0m)
    {
        ArgumentNullException.ThrowIfNull(payment);

        return new WalletChangeResponse(
            payment.Id, payment.Amount, payment.Method, payment.ReferenceNumber, payment.PaidAt, balance, settledDebt);
    }
}
