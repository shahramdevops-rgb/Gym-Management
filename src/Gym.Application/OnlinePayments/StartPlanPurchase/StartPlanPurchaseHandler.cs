using Gym.Application.Coaching;
using Gym.Application.Common;
using Gym.Application.Discounts;
using Gym.Application.Pricing;
using Gym.Domain.Common;
using Gym.Domain.Discounts;
using Gym.Domain.Notifications;
using Gym.Domain.Payments;
using Gym.Domain.Pricing;

namespace Gym.Application.OnlinePayments.StartPlanPurchase;

/// <summary>
/// A signed-in member starts to buy a plan for themselves (BUSINESS_RULES.md §17): the price is fixed
/// now, and the gateway opens a payment for it. Nothing is sold yet.
/// </summary>
/// <remarks>
/// The bank is first asked about the purchases they started before. Someone who paid and closed the
/// browser sees no plan until the gym has asked, and would buy a second one by mistake.
/// </remarks>
public sealed class StartPlanPurchaseHandler(
    IAppDbContext db,
    IOnlinePaymentPolicy policy,
    EarlierPurchases earlier,
    OnlinePaymentOpener opener,
    IGymCalendar calendar,
    TimeProvider time)
{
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
        if (await earlier.WasPlanPaidAsync(memberId, cancellationToken))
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
        var opened = await opener.OpenAsync(payment, Description(command.SessionCount), cancellationToken);

        return opened.IsFailure
            ? Result.Failure<StartedPurchaseResponse>(opened.Error)
            : new StartedPurchaseResponse(payment.Id, opened.Value, payment.Amount, startDate);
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

    /// <summary>What the member reads on the gateway's page.</summary>
    private static string Description(int sessionCount) => $"خرید پلن {SmsText.Number(sessionCount)} جلسه، باشگاه پاسارگاد";
}
