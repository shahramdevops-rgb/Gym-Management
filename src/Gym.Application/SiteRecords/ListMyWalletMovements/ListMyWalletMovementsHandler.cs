using Gym.Application.Coaching;
using Gym.Application.Common;
using Gym.Application.Common.Paging;
using Gym.Application.Wallets.ListWalletMovements;
using Gym.Domain.Common;

namespace Gym.Application.SiteRecords.ListMyWalletMovements;

/// <summary>
/// Everything that moved the member's own wallet, newest first, through the panel's list
/// (BUSINESS_RULES.md §18). It is how a member notices money taken from it that they did not spend.
/// </summary>
public sealed class ListMyWalletMovementsHandler(IAppDbContext db, ListWalletMovementsHandler movements)
{
    public async Task<Result<PagedResponse<MyWalletMovementResponse>>> Handle(
        Guid siteAccountId, ListWalletMovementsQuery query, CancellationToken cancellationToken)
    {
        var member = await CoachingAccess.MemberAsync(db, siteAccountId, cancellationToken);
        if (member.IsFailure)
        {
            return Result.Failure<PagedResponse<MyWalletMovementResponse>>(member.Error);
        }

        var page = await movements.Handle(member.Value.Id, query, cancellationToken);

        return page.IsFailure
            ? Result.Failure<PagedResponse<MyWalletMovementResponse>>(page.Error)
            : SitePages.Map(page.Value, MyWalletMovementResponse.From);
    }
}
