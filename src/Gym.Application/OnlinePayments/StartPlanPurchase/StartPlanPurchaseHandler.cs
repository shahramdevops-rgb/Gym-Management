using Gym.Application.Coaching;
using Gym.Application.Common;
using Gym.Application.Common.Gateway;
using Gym.Application.Discounts;
using Gym.Application.Pricing;
using Gym.Domain.Common;
using Gym.Domain.Discounts;
using Gym.Domain.Notifications;
using Gym.Domain.Payments;
using Gym.Domain.Pricing;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Gym.Application.OnlinePayments.StartPlanPurchase;

/// <summary>
/// A signed-in member starts to buy a plan for themselves (BUSINESS_RULES.md §17): the price is fixed
/// now, and the gateway opens a payment for it. Nothing is sold yet.
/// </summary>
/// <remarks>
/// The bank is first asked about the purchases they started before. Someone who paid and closed the
/// browser sees no plan until the gym has asked, and would buy a second one by mistake.
/// </remarks>
public sealed partial class StartPlanPurchaseHandler(
    IAppDbContext db,
    IOnlinePaymentPolicy policy,
    IPaymentGateway gateway,
    OnlinePaymentSettler settler,
    IGymCalendar calendar,
    TimeProvider time,
    ILogger<StartPlanPurchaseHandler> logger)
{
    /// <summary>
    /// The most of a member's open purchases asked about here: the ones the gym said yes to, then the
    /// newest. One given up at the bank stays open for a day, and the member is waiting; the background
    /// job asks about them all.
    /// </summary>
    public const int EarlierAsked = 5;

    /// <summary>No further question once they have taken this long: a gateway that hangs keeps each for 15 seconds.</summary>
    public static readonly TimeSpan AskEarlierFor = TimeSpan.FromSeconds(10);

    public async Task<Result<StartedPurchaseResponse>> Handle(
        Guid siteAccountId, StartPlanPurchaseCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (!policy.IsOpen)
        {
            return Result.Failure<StartedPurchaseResponse>(OnlinePaymentErrors.Closed);
        }

        var member = await CoachingAccess.MemberAsync(db, siteAccountId, cancellationToken);
        if (member.IsFailure)
        {
            return Result.Failure<StartedPurchaseResponse>(member.Error);
        }

        var memberId = member.Value.Id;
        if (await WasEarlierOnePaidAsync(memberId, cancellationToken))
        {
            return Result.Failure<StartedPurchaseResponse>(OnlinePaymentErrors.EarlierPaymentRecorded);
        }

        var today = calendar.Today();
        var allowed = await PlanPurchaseRules.CheckAsync(db, memberId, today, paid: null, cancellationToken);
        if (allowed.IsFailure)
        {
            return Result.Failure<StartedPurchaseResponse>(allowed.Error);
        }

        var prices = await PriceLists.CurrentAsync(db, cancellationToken);
        if (prices.SessionPrice is not { } sessionPrice)
        {
            return Result.Failure<StartedPurchaseResponse>(PricingErrors.SessionPriceNotSet);
        }

        var startDate = await PlanPurchaseRules.StartDateAsync(db, memberId, today, cancellationToken);

        // Saved before the gateway hears of it, so there is no payment there the gym has no row for.
        var started = await SaveStartedAsync(memberId, command, sessionPrice, today, cancellationToken);
        if (started.IsFailure)
        {
            return Result.Failure<StartedPurchaseResponse>(started.Error);
        }

        var payment = started.Value;

        var opened = await gateway.StartAsync(
            new GatewayPaymentRequest(payment.Id, payment.Amount, Description(payment.SessionCount)), cancellationToken);
        if (opened is not { Authority: { } authority, PayUrl: { } payUrl })
        {
            payment.MarkFailed(time.GetUtcNow());
            await db.SaveChangesAsync(cancellationToken);

            return Result.Failure<StartedPurchaseResponse>(OnlinePaymentErrors.GatewayUnavailable);
        }

        payment.SendToBank(authority);
        await db.SaveChangesAsync(cancellationToken);

        return new StartedPurchaseResponse(payment.Id, payUrl, payment.Amount, startDate);
    }

    /// <summary>
    /// The payment with its price, and the discount of its code, both fixed now. From this row on it holds
    /// one use of the code (§3), so the code is asked under its lock.
    /// </summary>
    private async Task<Result<OnlinePayment>> SaveStartedAsync(
        Guid memberId, StartPlanPurchaseCommand command, decimal sessionPrice, DateOnly today, CancellationToken cancellationToken)
    {
        await using var transaction = await db.BeginTransactionAsync(cancellationToken);
        await db.LockMemberAsync(memberId, cancellationToken);

        var now = time.GetUtcNow();
        AppliedDiscount? discount = null;
        if (!string.IsNullOrWhiteSpace(command.DiscountCode))
        {
            var taken = await DiscountRules.TakeAsync(
                db, command.DiscountCode, memberId, command.SessionCount * sessionPrice, today, now, cancellationToken);
            if (taken.IsFailure)
            {
                return Result.Failure<OnlinePayment>(taken.Error);
            }

            discount = taken.Value;
        }

        var started = OnlinePayment.StartPlan(memberId, command.SessionCount, sessionPrice, now, discount);
        if (started.IsFailure)
        {
            return started;
        }

        db.OnlinePayments.Add(started.Value);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return started;
    }

    /// <summary>
    /// Settles the member's open purchases as their return from the bank would.
    /// </summary>
    /// <returns>
    /// Whether one of them turned out to be paid. No answer is not a yes: a gateway that is down cannot
    /// open the new payment either, and one it never answers about must not stop the member for days.
    /// </returns>
    private async Task<bool> WasEarlierOnePaidAsync(Guid memberId, CancellationToken cancellationToken)
    {
        var open = await db.OnlinePayments.AsNoTracking()
            .Where(row => row.MemberId == memberId && row.Status == OnlinePaymentStatus.Open && row.Authority != null)
            .OrderByDescending(row => row.AcceptedAt != null)
            .ThenByDescending(row => row.StartedAt)
            .Select(row => row.Id)
            .Take(EarlierAsked)
            .ToListAsync(cancellationToken);
        if (open.Count == 0)
        {
            return false;
        }

        var asking = time.GetTimestamp();
        foreach (var id in open)
        {
            if (time.GetElapsedTime(asking) >= AskEarlierFor)
            {
                break;
            }

            try
            {
                await settler.SettleAsync(id, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // The job tries again. Money the gym said yes to still refuses this purchase, below.
                LogNotSettled(logger, exception, id);
            }

            db.ChangeTracker.Clear();
        }

        // All of them, asked about or not: their return or the job may have settled one meanwhile.
        return await db.OnlinePayments.AnyAsync(
            row => open.Contains(row.Id) && row.Status == OnlinePaymentStatus.Paid, cancellationToken);
    }

    /// <summary>What the member reads on the gateway's page. Nothing about who they are goes with it.</summary>
    private static string Description(int sessionCount) => $"خرید پلن {SmsText.Number(sessionCount)} جلسه، باشگاه پاسارگاد";

    [LoggerMessage(Level = LogLevel.Error, Message = "Online payment {OnlinePaymentId} could not be settled as its member started another purchase; the job tries again")]
    private static partial void LogNotSettled(ILogger logger, Exception exception, Guid onlinePaymentId);
}
