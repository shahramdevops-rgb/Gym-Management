using Gym.Application.Common;
using Gym.Domain.Cafe;
using Gym.Domain.Common;
using Gym.Domain.Payments;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Cafe.CreateCafeOrder;

/// <summary>
/// The key the desk sends with each order, so the same one sent twice is written once
/// (BUSINESS_RULES.md §8): when its answer is lost the desk presses again, and the same goods may
/// really be sold twice in a minute, so only the screen knows which of the two it is.
/// </summary>
internal static class CafeOrderRequests
{
    /// <summary>
    /// Fails when this request was already written, and says so differently when what was written is
    /// not what is asked now: the desk may have changed the cart or the payment before pressing again.
    /// </summary>
    public static async Task<Result> CheckNewAsync(
        IAppDbContext db, CreateCafeOrderCommand command, CancellationToken cancellationToken)
    {
        // None from a page opened before this key existed: its orders are taken as they always were.
        if (command.RequestId is not { } requestId)
        {
            return Result.Success();
        }

        var entered = await db.CafeOrders.AsNoTracking()
            .Where(order => order.RequestId == requestId)
            .Select(order => new
            {
                order.Id,
                order.MemberId,
                order.AttendanceId,
                order.CancelledAt,
                Lines = order.Items.Select(item => new CafeOrderLine(item.ProductId, item.Quantity)).ToList(),
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (entered is null)
        {
            return Result.Success();
        }

        var payments = await db.Payments.AsNoTracking()
            .Where(payment => payment.CafeOrderId == entered.Id)
            .Select(payment => new { payment.Amount, payment.Method })
            .ToListAsync(cancellationToken);

        // The till ties a member's order to their open visit by itself, so only a guest's order, which
        // names nobody, is known by its visit.
        var sameBuyer = entered.MemberId == command.MemberId
            && (command.MemberId is not null || entered.AttendanceId == command.AttendanceId);
        var sameLines = entered.Lines.Count == command.Items.Count && entered.Lines.All(command.Items.Contains);
        // What the wallet paid by itself is not in the request, so it is no difference, unless the desk
        // has meanwhile chosen to leave the wallet alone.
        var asked = command.Payment is { Amount: > 0 } payment ? payment : null;
        var handedOver = asked?.Method == PaymentMethod.Wallet
            ? payments
            : payments.Where(row => row.Method != PaymentMethod.Wallet).ToList();
        var samePayment = (asked is null
                ? handedOver.Count == 0
                : handedOver.Count == 1 && handedOver[0].Amount == asked.Amount && handedOver[0].Method == asked.Method)
            && (!command.LeaveWallet || handedOver.Count == payments.Count);

        return Result.Failure(sameBuyer && sameLines && samePayment && entered.CancelledAt is null
            ? CafeOrderErrors.AlreadyEntered
            : CafeOrderErrors.AlreadyEnteredDifferently);
    }
}
