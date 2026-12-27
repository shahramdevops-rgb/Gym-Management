using Gym.Application.Coaching;
using Gym.Application.Common;
using Gym.Application.Members;
using Gym.Application.Payments;
using Gym.Application.Pricing;
using Gym.Application.Wallets;
using Gym.Domain.Common;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.SiteRecords.GetMyWallet;

/// <summary>
/// «کیف پول من»: the signed-in member's own balance (BUSINESS_RULES.md §18 <i>In the app</i>). A site user
/// (§16) has no wallet, so they are told of none.
/// </summary>
public sealed class GetMyWalletHandler(IAppDbContext db, IOnlinePaymentPolicy gateway)
{
    public async Task<Result<MyWalletResponse>> Handle(Guid siteAccountId, CancellationToken cancellationToken)
    {
        var member = await CoachingAccess.MemberAsync(db, siteAccountId, cancellationToken);
        if (member.IsFailure)
        {
            return Result.Failure<MyWalletResponse>(member.Error);
        }

        var hasWallet = await db.Members.Where(SiteUserRule.IsGymMember(db))
            .AnyAsync(row => row.Id == member.Value.Id, cancellationToken);
        if (!hasWallet)
        {
            return new MyWalletResponse(IsShown: false, CanBeCharged: false, Balance: 0m, OnlineCharge: null, PayableDebt: 0m);
        }

        var settings = await WalletSettingsRow.CurrentAsync(db, cancellationToken);
        var balance = await WalletLedger.GetBalanceAsync(db, member.Value.Id, cancellationToken);
        var debt = await AutomaticWallet.GetPayableDebtAsync(db, member.Value.Id, cancellationToken);

        var prices = await PriceLists.CurrentAsync(db, cancellationToken);
        var onlineCharge = gateway.IsOpen
            ? settings.OnlineRangeFor(balance - debt, prices.LargestPlanPrice)
            : null;

        return new MyWalletResponse(settings.IsEnabled || balance > 0, settings.IsEnabled, balance, onlineCharge, debt);
    }
}
