using Gym.Application.Common;
using Gym.Application.Payments;
using Gym.Domain.Common;
using Gym.Domain.Members;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Wallets.GetMemberWallet;

/// <summary>
/// A member's balance (BUSINESS_RULES.md §18 <i>Who sees and does what</i>). Owner and Staff: the desk
/// has to know it before it can offer to pay from it.
/// </summary>
public sealed class GetMemberWalletHandler(IAppDbContext db)
{
    public async Task<Result<MemberWalletResponse>> Handle(Guid memberId, CancellationToken cancellationToken)
    {
        var exists = await db.Members.AsNoTracking().AnyAsync(member => member.Id == memberId, cancellationToken);
        if (!exists)
        {
            return Result.Failure<MemberWalletResponse>(MemberErrors.NotFound);
        }

        return new MemberWalletResponse(
            await WalletLedger.GetBalanceAsync(db, memberId, cancellationToken),
            await WalletLedger.WasChargedOnlineAsync(db, memberId, cancellationToken),
            await AutomaticWallet.GetPayableDebtAsync(db, memberId, cancellationToken));
    }
}
