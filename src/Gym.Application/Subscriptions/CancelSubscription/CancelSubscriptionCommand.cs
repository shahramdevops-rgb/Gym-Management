namespace Gym.Application.Subscriptions.CancelSubscription;

/// <param name="Reason">Why it is cancelled; its money's rows carry it too (BUSINESS_RULES.md §4 <i>Cancel</i>).</param>
/// <param name="NeverReceivedAmount">
/// Set when the Owner says that what the desk entered as taken for it never came (BUSINESS_RULES.md §18): all
/// that would be undone, as the form showed it (<see cref="Payments.PreviewCancel.CancelPreviewResponse.ToUndo"/>).
/// That money comes off the money received and does not go on the wallet. Refused from Staff, and when it is no
/// longer that much.
/// </param>
public sealed record CancelSubscriptionCommand(string Reason, decimal? NeverReceivedAmount = null);
