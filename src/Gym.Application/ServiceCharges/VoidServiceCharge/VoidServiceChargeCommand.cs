namespace Gym.Application.ServiceCharges.VoidServiceCharge;

/// <param name="Reason">
/// Why the charge is being undone. Required: a voided charge is kept, not erased, and the reason
/// is the whole record of what happened (BUSINESS_RULES.md §5, §7).
/// </param>
/// <param name="NeverReceivedAmount">
/// Set when the Owner says that what the desk entered as taken for it never came (BUSINESS_RULES.md §18): all
/// that would be undone, as the form showed it (<see cref="Payments.PreviewCancel.CancelPreviewResponse.ToUndo"/>).
/// That money comes off the money received and does not go on the wallet. Refused from Staff, and when it is no
/// longer that much.
/// </param>
public sealed record VoidServiceChargeCommand(string Reason, decimal? NeverReceivedAmount = null);
