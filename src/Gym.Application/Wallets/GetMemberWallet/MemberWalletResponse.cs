namespace Gym.Application.Wallets.GetMemberWallet;

/// <summary>What is on a member's wallet now; zero for one who never used it.</summary>
public sealed record MemberWalletResponse(decimal Balance);
