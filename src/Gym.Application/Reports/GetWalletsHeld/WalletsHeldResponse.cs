namespace Gym.Application.Reports.GetWalletsHeld;

/// <summary>What the gym holds for its members now (BUSINESS_RULES.md §18 <i>In the reports</i>).</summary>
/// <param name="Total">Every member's wallet balance, added up; zero while nobody has used one.</param>
public sealed record WalletsHeldResponse(decimal Total);
