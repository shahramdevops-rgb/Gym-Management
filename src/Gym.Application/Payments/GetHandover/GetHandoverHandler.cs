using Gym.Application.Common;
using Gym.Domain.Common;
using Gym.Domain.Payments;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Payments.GetHandover;

/// <summary>
/// <c>GET /api/payments/{id}/handover</c>: what «این پول دریافت نشده بود» would undo, read before the Owner
/// says yes (BUSINESS_RULES.md §18). Owner only.
/// </summary>
public sealed class GetHandoverHandler(IAppDbContext db)
{
    public async Task<Result<HandoverResponse>> Handle(Guid paymentId, CancellationToken cancellationToken)
    {
        var payment = await db.Payments.AsNoTracking().SingleOrDefaultAsync(row => row.Id == paymentId, cancellationToken);
        if (payment is null)
        {
            return Result.Failure<HandoverResponse>(PaymentErrors.NotFound);
        }

        var standing = await Handovers.StandingWithAsync(db, payment, cancellationToken);
        if (standing.All(row => row.Id != paymentId))
        {
            return Result.Failure<HandoverResponse>(
                payment.WasTakenAtTheDesk ? PaymentErrors.NoLongerStands : PaymentErrors.CannotBeUndone);
        }

        return new HandoverResponse(
            standing.Sum(row => row.Amount), await Handovers.DescribeAsync(db, standing, cancellationToken));
    }
}
