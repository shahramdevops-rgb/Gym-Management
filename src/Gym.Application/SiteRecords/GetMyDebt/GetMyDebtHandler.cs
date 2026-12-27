using Gym.Application.Coaching;
using Gym.Application.Common;
using Gym.Application.Members.GetMemberDebt;
using Gym.Application.Payments;
using Gym.Domain.Common;
using Gym.Domain.Payments;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.SiteRecords.GetMyDebt;

/// <summary>
/// The member's own debt, through the panel's breakdown (BUSINESS_RULES.md §15), and how it may be paid in
/// the app now (§17 <i>Paying a debt</i>). It promises nothing: paying checks everything again.
/// </summary>
public sealed class GetMyDebtHandler(IAppDbContext db, GetMemberDebtHandler debts, IOnlinePaymentPolicy gateway)
{
    public async Task<Result<MyDebtResponse>> Handle(Guid siteAccountId, CancellationToken cancellationToken)
    {
        var member = await CoachingAccess.MemberAsync(db, siteAccountId, cancellationToken);
        if (member.IsFailure)
        {
            return Result.Failure<MyDebtResponse>(member.Error);
        }

        var memberId = member.Value.Id;
        var debt = await debts.Handle(memberId, cancellationToken);
        if (debt.IsFailure)
        {
            return Result.Failure<MyDebtResponse>(debt.Error);
        }

        return MyDebtResponse.From(
            debt.Value,
            gateway.IsOpen,
            await WalletLedger.GetBalanceAsync(db, memberId, cancellationToken),
            await db.OnlinePayments.AnyAsync(
                row => row.MemberId == memberId
                    && row.Purpose == OnlinePaymentPurpose.Debt
                    && row.Status == OnlinePaymentStatus.Open
                    && row.AcceptedAt != null,
                cancellationToken));
    }
}
