using Gym.Application.Coaching;
using Gym.Application.Common;
using Gym.Application.Common.Gateway;
using Gym.Application.Pricing;
using Gym.Domain.Common;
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
    IPaymentGateway gateway,
    EarlierPurchases earlier,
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
        if (await earlier.WasOnePaidAsync(memberId, cancellationToken))
        {
            return Result.Failure<StartedPurchaseResponse>(OnlinePaymentErrors.EarlierPaymentRecorded);
        }

        var today = calendar.Today();
        var allowed = await PlanPurchaseRules.CheckAsync(db, memberId, today, purchaseId: null, cancellationToken);
        if (allowed.IsFailure)
        {
            return Result.Failure<StartedPurchaseResponse>(allowed.Error);
        }

        var prices = await PriceLists.CurrentAsync(db, cancellationToken);
        if (prices.SessionPrice is not { } sessionPrice)
        {
            return Result.Failure<StartedPurchaseResponse>(PricingErrors.SessionPriceNotSet);
        }

        var started = OnlinePayment.StartPlan(memberId, command.SessionCount, sessionPrice, time.GetUtcNow());
        if (started.IsFailure)
        {
            return Result.Failure<StartedPurchaseResponse>(started.Error);
        }

        var startDate = await PlanPurchaseRules.StartDateAsync(db, memberId, today, cancellationToken);

        // Saved before the gateway hears of it, so there is no payment there the gym has no row for.
        var payment = started.Value;
        db.OnlinePayments.Add(payment);
        await db.SaveChangesAsync(cancellationToken);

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

    /// <summary>What the member reads on the gateway's page. Nothing about who they are goes with it.</summary>
    private static string Description(int sessionCount) => $"خرید پلن {SmsText.Number(sessionCount)} جلسه، باشگاه پاسارگاد";
}
