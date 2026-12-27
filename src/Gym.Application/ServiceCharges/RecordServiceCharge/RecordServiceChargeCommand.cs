using System.Text.Json.Serialization;

using Gym.Domain.ServiceCharges;

namespace Gym.Application.ServiceCharges.RecordServiceCharge;

/// <param name="Kind">
/// <see cref="ServiceChargeKind.Cardio"/> (هوازی), <see cref="ServiceChargeKind.Analysis"/>
/// (آنالیز, task 6.5.29) or <see cref="ServiceChargeKind.Other"/> (متفرقه, task 6.5.36): each is a
/// single typed amount, so a new kind was a frontend change rather than a new endpoint.
/// </param>
/// <param name="LeaveWallet">
/// Whether the member's wallet is left alone this time. Otherwise a هوازی comes off it by itself, as far
/// as it goes (§18 <i>By itself</i>); a sale at the desk never does.
/// </param>
public sealed record RecordServiceChargeCommand(
    [property: JsonConverter(typeof(JsonStringEnumConverter<ServiceChargeKind>))] ServiceChargeKind Kind,
    decimal Amount,
    bool LeaveWallet = false);
