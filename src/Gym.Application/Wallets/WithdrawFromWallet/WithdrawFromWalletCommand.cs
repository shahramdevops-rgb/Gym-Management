using System.Text.Json.Serialization;

using Gym.Domain.Payments;

namespace Gym.Application.Wallets.WithdrawFromWallet;

/// <summary>Money given back to the member from their wallet (پس دادن موجودی).</summary>
/// <param name="Method">How the money leaves the gym.</param>
/// <param name="Reason">Always asked (§18): it is also how a charge entered by mistake is put right.</param>
public sealed record WithdrawFromWalletCommand(
    decimal Amount,
    [property: JsonConverter(typeof(JsonStringEnumConverter<PaymentMethod>))] PaymentMethod Method,
    string? ReferenceNumber,
    string Reason);
