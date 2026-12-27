using Gym.Application.Coaching;
using Gym.Application.Common;
using Gym.Domain.Common;
using Gym.Domain.Payments;

namespace Gym.Application.OnlinePayments.StartDebtPayment;

/// <summary>
/// A signed-in member starts to pay some of what they owe through the gateway (BUSINESS_RULES.md §17
/// <i>Paying a debt</i>): the ticked items, each whole, in one payment. Nothing is paid until the bank has
/// said so, and what is still owed is asked again then (<see cref="OnlinePaymentSettler"/>).
/// </summary>
/// <remarks>
/// As before a plan, the bank is first asked about the payments of a debt they started before: someone who
/// paid and closed the browser still reads the debt until the gym has asked, and would pay it again.
/// </remarks>
public sealed class StartDebtPaymentHandler(
    IAppDbContext db,
    IOnlinePaymentPolicy policy,
    EarlierPurchases earlier,
    OnlinePaymentOpener opener,
    TimeProvider time)
{
    /// <summary>What the member reads on the gateway's page.</summary>
    private const string Description = "پرداخت بدهی، باشگاه پاسارگاد";

    public async Task<Result<StartedDebtPaymentResponse>> Handle(
        Guid siteAccountId, StartDebtPaymentCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (!policy.IsOpen)
        {
            return Result.Failure<StartedDebtPaymentResponse>(OnlinePaymentErrors.DebtClosed);
        }

        var member = await CoachingAccess.MemberAsync(db, siteAccountId, cancellationToken);
        if (member.IsFailure)
        {
            return Result.Failure<StartedDebtPaymentResponse>(member.Error);
        }

        if (await earlier.WasDebtPaidAsync(member.Value.Id, cancellationToken))
        {
            return Result.Failure<StartedDebtPaymentResponse>(OnlinePaymentErrors.EarlierDebtPaymentRecorded);
        }

        var owed = await DebtPaymentRules.CheckAsync(db, member.Value.Id, command.Items, paid: null, cancellationToken);
        if (owed.IsFailure)
        {
            return Result.Failure<StartedDebtPaymentResponse>(owed.Error);
        }

        var started = OnlinePayment.StartDebt(member.Value.Id, owed.Value, time.GetUtcNow());
        if (started.IsFailure)
        {
            return Result.Failure<StartedDebtPaymentResponse>(started.Error);
        }

        // Saved before the gateway hears of it, so there is no payment there the gym has no row for.
        var payment = started.Value;
        db.OnlinePayments.Add(payment);
        await db.SaveChangesAsync(cancellationToken);

        var opened = await opener.OpenAsync(payment, Description, cancellationToken);

        return opened.IsFailure
            ? Result.Failure<StartedDebtPaymentResponse>(opened.Error)
            : new StartedDebtPaymentResponse(payment.Id, opened.Value, payment.Amount);
    }
}
