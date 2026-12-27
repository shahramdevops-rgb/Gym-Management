namespace Gym.Application.SiteRecords.GetMyPlan;

/// <summary>
/// The member's plan at a glance (BUSINESS_RULES.md §15 <i>The member's own records</i>).
/// </summary>
/// <param name="Current">
/// The plan the member list shows the member's sessions from
/// (<see cref="Domain.Subscriptions.SubscriptionSchedule.CurrentPlan"/>): the active one, else the
/// frozen one, else the soonest bought for later, else the one that ended last. <c>null</c> for a
/// member who never had one.
/// </param>
/// <param name="Waiting">
/// The plans bought for later besides <paramref name="Current"/>, the soonest first: several may wait,
/// each for the one before it (§17 <i>What is sold, to whom</i>).
/// </param>
public sealed record MyPlanResponse(SitePlanResponse? Current, IReadOnlyList<SitePlanResponse> Waiting);
