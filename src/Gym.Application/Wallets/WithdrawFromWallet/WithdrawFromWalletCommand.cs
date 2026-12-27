using System.Text.Json.Serialization;

using Gym.Domain.Payments;

namespace Gym.Application.Wallets.WithdrawFromWallet;

/// <summary>Money given back to the member from their wallet (پس دادن موجودی).</summary>
/// <param name="Method">How the money leaves the gym.</param>
/// <param name="Reason">Always asked (§18): it is also how a charge entered by mistake is put right.</param>
/// <param name="RequestId">As a charge's: the same giving back sent twice is written once.</param>
/// <param name="IsDeskMistake">
/// The Owner says that it puts right a charge the desk entered by mistake. Only then may the money of a
/// wallet that was ever charged online leave by another way than a bank transfer (§18).
/// </param>
public sealed record WithdrawFromWalletCommand(
    decimal Amount,
    [property: JsonConverter(typeof(JsonStringEnumConverter<PaymentMethod>))] PaymentMethod Method,
    string? ReferenceNumber,
    string Reason,
    Guid RequestId,
    bool IsDeskMistake = false);
