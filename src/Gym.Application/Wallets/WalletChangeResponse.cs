using System.Text.Json.Serialization;

using Gym.Domain.Payments;

namespace Gym.Application.Wallets;

/// <summary>A charge or a withdrawal that was just written, and what the wallet holds after it.</summary>
/// <param name="PaymentId">The row in the payments, as «پرداخت‌ها» lists it.</param>
/// <param name="Balance">What is on the wallet now.</param>
public sealed record WalletChangeResponse(
    Guid PaymentId,
    decimal Amount,
    [property: JsonConverter(typeof(JsonStringEnumConverter<PaymentMethod>))] PaymentMethod Method,
    string? ReferenceNumber,
    DateTimeOffset PaidAt,
    decimal Balance)
{
    public static WalletChangeResponse From(Payment payment, decimal balance)
    {
        ArgumentNullException.ThrowIfNull(payment);

        return new WalletChangeResponse(
            payment.Id, payment.Amount, payment.Method, payment.ReferenceNumber, payment.PaidAt, balance);
    }
}
