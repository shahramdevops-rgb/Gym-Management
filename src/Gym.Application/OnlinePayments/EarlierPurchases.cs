using Gym.Application.Common;
using Gym.Domain.Payments;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Gym.Application.OnlinePayments;

/// <summary>
/// Asks the bank about the payments a member started before, as they start to buy, to charge or to pay a
/// debt again (BUSINESS_RULES.md §17 <i>The payment</i> and <i>Paying a debt</i>, §18 <i>Charging it</i>).
/// Someone who paid and closed the browser sees no plan, no new balance and the old debt until the gym has
/// asked, and would pay again by mistake.
/// </summary>
public sealed partial class EarlierPurchases(
    IAppDbContext db, OnlinePaymentSettler settler, TimeProvider time, ILogger<EarlierPurchases> logger)
{
    /// <summary>
    /// The most of a member's open purchases asked about here: the ones the gym said yes to, then the
    /// newest. One given up at the bank stays open for a day, and the member is waiting; the background
    /// job asks about them all.
    /// </summary>
    public const int MostAsked = 5;

    /// <summary>No further question once they have taken this long: a gateway that hangs keeps each for 15 seconds.</summary>
    public static readonly TimeSpan AskFor = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Settles the plans the member is still buying at the bank, as their return from it would. Called
    /// before a transaction is opened: no lock is held while the bank is asked. An open charge of their
    /// wallet is not asked about: it can never become a second plan.
    /// </summary>
    /// <returns>
    /// Whether one of them turned out to be paid. No answer is not a yes: one the bank never answers about
    /// must not stop the member for days. While the gateway is down it cannot open a new payment either
    /// (§17), and a purchase from the wallet goes on (§18 <i>In the app</i>).
    /// </returns>
    public Task<bool> WasPlanPaidAsync(Guid memberId, CancellationToken cancellationToken) =>
        WasOnePaidAsync(db.OnlinePayments.Where(row => row.MemberId == memberId && row.Purpose == OnlinePaymentPurpose.Plan), cancellationToken);

    /// <summary>The same for the charges of their wallet that are still at the bank.</summary>
    public Task<bool> WasChargePaidAsync(Guid memberId, CancellationToken cancellationToken) =>
        WasOnePaidAsync(db.OnlinePayments.Where(row => row.MemberId == memberId && row.Purpose == OnlinePaymentPurpose.WalletCharge), cancellationToken);

    /// <summary>The same for what they owe, whichever items an earlier payment was for.</summary>
    public Task<bool> WasDebtPaidAsync(Guid memberId, CancellationToken cancellationToken) =>
        WasOnePaidAsync(db.OnlinePayments.Where(row => row.MemberId == memberId && row.Purpose == OnlinePaymentPurpose.Debt), cancellationToken);

    private async Task<bool> WasOnePaidAsync(IQueryable<OnlinePayment> payments, CancellationToken cancellationToken)
    {
        var open = await payments.AsNoTracking()
            .Where(row => row.Status == OnlinePaymentStatus.Open && row.Authority != null)
            .OrderByDescending(row => row.AcceptedAt != null)
            .ThenByDescending(row => row.StartedAt)
            .Select(row => row.Id)
            .Take(MostAsked)
            .ToListAsync(cancellationToken);
        if (open.Count == 0)
        {
            return false;
        }

        var asking = time.GetTimestamp();
        foreach (var id in open)
        {
            if (time.GetElapsedTime(asking) >= AskFor)
            {
                break;
            }

            try
            {
                await settler.SettleAsync(id, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // The job tries again. Money the gym said yes to still refuses the new purchase, by its rules.
                LogNotSettled(logger, exception, id);
            }

            db.ChangeTracker.Clear();
        }

        // All of them, asked about or not: their return or the job may have settled one meanwhile.
        return await db.OnlinePayments.AnyAsync(
            row => open.Contains(row.Id) && row.Status == OnlinePaymentStatus.Paid, cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Online payment {OnlinePaymentId} could not be settled as its member started another purchase; the job tries again")]
    private static partial void LogNotSettled(ILogger logger, Exception exception, Guid onlinePaymentId);
}
