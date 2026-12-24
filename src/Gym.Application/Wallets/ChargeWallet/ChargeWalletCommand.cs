using System.Text.Json.Serialization;

using Gym.Domain.Payments;

namespace Gym.Application.Wallets.ChargeWallet;

/// <summary>Money the member handed over at the desk to keep on their wallet.</summary>
public sealed record ChargeWalletCommand(
    decimal Amount,
    [property: JsonConverter(typeof(JsonStringEnumConverter<PaymentMethod>))] PaymentMethod Method,
    string? ReferenceNumber);
