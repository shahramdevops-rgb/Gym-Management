using System.Text.Json.Serialization;

using Gym.Domain.Payments;

namespace Gym.Application.Wallets.ChargeWallet;

/// <summary>Money the member handed over at the desk to keep on their wallet.</summary>
/// <param name="RequestId">
/// A new id for each charge the desk enters, sent again unchanged when the answer was lost, so the same
/// charge is never written twice (BUSINESS_RULES.md §18 <i>Charging it</i>).
/// </param>
public sealed record ChargeWalletCommand(
    decimal Amount,
    [property: JsonConverter(typeof(JsonStringEnumConverter<PaymentMethod>))] PaymentMethod Method,
    string? ReferenceNumber,
    Guid RequestId);
