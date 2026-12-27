using Gym.Application.Coaching;
using Gym.Application.Common;
using Gym.Application.Members;
using Gym.Application.Payments;
using Gym.Application.Pricing;
using Gym.Application.Wallets;
using Gym.Domain.Common;
using Gym.Domain.Payments;

using Microsoft.EntityFrameworkCore;

namespace Gym.Application.OnlinePayments.StartWalletCharge;

/// <summary>
/// A signed-in member starts to charge their own wallet through the gateway (BUSINESS_RULES.md §18
/// <i>Charging it</i>). The limits and the switches are asked now and not again: once the bank has the
/// member's money, it goes on their wallet whatever has changed meanwhile.
/// </summary>
/// <remarks>
/// As before a plan (§17), the bank is first asked about the charges they started before: someone who
/// paid and closed the browser sees the old balance until the gym has asked, and would pay again.
/// </remarks>
public sealed class StartWalletChargeHandler(
    IAppDbContext db,
    IOnlinePaymentPolicy policy,
    EarlierPurchases earlier,
    OnlinePaymentOpener opener,
    TimeProvider time)
{
    /// <summary>What the member reads on the gateway's page.</summary>
    private const string Description = "شارژ کیف پول، باشگاه پاسارگاد";

    public async Task<Result<StartedChargeResponse>> Handle(
        Guid siteAccountId, StartWalletChargeCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var settings = await WalletSettingsRow.CurrentAsync(db, cancellationToken);
        if (!policy.IsOpen || !settings.IsOnlineEnabled)
        {
            return Result.Failure<StartedChargeResponse>(WalletErrors.OnlineClosed);
        }

        var found = await CoachingAccess.MemberAsync(db, siteAccountId, cancellationToken);
        if (found.IsFailure)
        {
            return Result.Failure<StartedChargeResponse>(found.Error);
        }

        var member = found.Value;
        if (await db.Members.Where(SiteUserRule.IsSiteUser(db)).AnyAsync(row => row.Id == member.Id, cancellationToken))
        {
            return Result.Failure<StartedChargeResponse>(OnlinePaymentErrors.MembersOnly);
        }

        if (await earlier.WasChargePaidAsync(member.Id, cancellationToken))
        {
            return Result.Failure<StartedChargeResponse>(WalletErrors.EarlierChargeRecorded);
        }

        // Paid and accepted, its verification not heard yet: on its way to the wallet, as §17 has it for a plan.
        var isOneOnItsWay = await db.OnlinePayments.AnyAsync(
            row => row.MemberId == member.Id
                && row.Purpose == OnlinePaymentPurpose.WalletCharge
                && row.Status == OnlinePaymentStatus.Open
                && row.AcceptedAt != null,
            cancellationToken);
        if (isOneOnItsWay)
        {
            return Result.Failure<StartedChargeResponse>(WalletErrors.EarlierChargeUnsettled);
        }

        var prices = await PriceLists.CurrentAsync(db, cancellationToken);
        var balance = await WalletLedger.GetBalanceAsync(db, member.Id, cancellationToken);
        var debt = await AutomaticWallet.GetPayableDebtAsync(db, member.Id, cancellationToken);
        var allowed = settings.CheckCharge(command.Amount, balance - debt, prices.LargestPlanPrice);
        if (allowed.IsFailure)
        {
            return Result.Failure<StartedChargeResponse>(allowed.Error);
        }

        var started = OnlinePayment.StartWalletCharge(member.Id, command.Amount, time.GetUtcNow());
        if (started.IsFailure)
        {
            return Result.Failure<StartedChargeResponse>(started.Error);
        }

        // Saved before the gateway hears of it, so there is no payment there the gym has no row for.
        var payment = started.Value;
        db.OnlinePayments.Add(payment);
        await db.SaveChangesAsync(cancellationToken);

        var opened = await opener.OpenAsync(payment, Description, cancellationToken);

        return opened.IsFailure
            ? Result.Failure<StartedChargeResponse>(opened.Error)
            : new StartedChargeResponse(payment.Id, opened.Value, payment.Amount);
    }
}
