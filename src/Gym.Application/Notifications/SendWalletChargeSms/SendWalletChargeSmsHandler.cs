using Gym.Application.Common;
using Gym.Application.Common.Sms;
using Gym.Application.Payments;
using Gym.Domain.Notifications;
using Gym.Domain.Payments;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Gym.Application.Notifications.SendWalletChargeSms;

/// <summary>
/// Sends the member's SMS about one charge of their wallet (BUSINESS_RULES.md §18 <i>The SMS for a charge</i>,
/// task 18.3), asked for by <see cref="WalletChargeSms"/> when the desk recorded it.
/// </summary>
/// <remarks>
/// <para>
/// <b>Everything is checked again here</b>, as the subscription receipt does: the job may run the next
/// morning, and by then the Owner may have turned the kind off or the member been deactivated.
/// </para>
/// <para>
/// <b>The balance is the one right after the charge</b>, worked out from the wallet's own rows up to
/// it, not the balance now: the text says «پس از شارژ», and money spent or given back since does not
/// make it wrong. The debts the charge paid at once are part of it, and the text says how much they were.
/// </para>
/// <para>
/// <b>Written, then sent.</b> The row is saved <c>Pending</c> before the request, and the unique index
/// on the charge refuses a second one. A job made again after a stop finds the row still
/// <c>Pending</c> and marks it <c>Unknown</c>, since the request may have left.
/// </para>
/// <para>
/// No HTTP endpoint calls this; Gym.Infrastructure/Jobs runs it with Hangfire, one at a time.
/// </para>
/// </remarks>
public sealed partial class SendWalletChargeSmsHandler(
    IAppDbContext db,
    IGymCalendar calendar,
    TimeProvider time,
    ISmsSender sender,
    SmsRetrySchedule retries,
    WalletChargeSms sms,
    ILogger<SendWalletChargeSmsHandler> logger)
{
    private const NotificationKind Kind = NotificationKind.WalletCharge;

    public async Task<WalletChargeSmsOutcome> Handle(Guid paymentId, CancellationToken cancellationToken)
    {
        var outcome = await SendAsync(paymentId, cancellationToken);
        LogOutcome(logger, paymentId, outcome);

        return outcome;
    }

    private async Task<WalletChargeSmsOutcome> SendAsync(Guid paymentId, CancellationToken cancellationToken)
    {
        // These run one at a time, so a row found Pending was left by a job that stopped.
        var written = await db.Notifications
            .SingleOrDefaultAsync(notification => notification.PaymentId == paymentId, cancellationToken);
        if (written is not null)
        {
            if (written.MarkInterrupted().IsFailure)
            {
                return WalletChargeSmsOutcome.AlreadyWritten;
            }

            await db.SaveChangesAsync(cancellationToken);
            return WalletChargeSmsOutcome.Interrupted;
        }

        var settings = await SmsSettingsRow.CurrentAsync(db, cancellationToken);
        if (!settings.Enabled || !settings.WalletChargeEnabled)
        {
            return WalletChargeSmsOutcome.Off;
        }

        // A job whose time came while the server was down may run at night: it waits for 10:00.
        if (!SmsSettings.IsWithinSendingHours(Kind, calendar.TimeOfDay()))
        {
            sms.Queue(paymentId);
            return WalletChargeSmsOutcome.Deferred;
        }

        if (await BuildAsync(paymentId, cancellationToken) is not { } notification)
        {
            return WalletChargeSmsOutcome.NoLongerDue;
        }

        if (!await TryWriteAsync(notification, cancellationToken))
        {
            return WalletChargeSmsOutcome.AlreadyWritten;
        }

        return await SendWithRetriesAsync(notification, cancellationToken);
    }

    /// <summary>The message, or <c>null</c> when it is no longer due.</summary>
    private async Task<Notification?> BuildAsync(Guid paymentId, CancellationToken cancellationToken)
    {
        var charge = await db.Payments.AsNoTracking()
            .SingleAsync(payment => payment.Id == paymentId, cancellationToken);

        // Only a charge is ever queued, so anything else here is a bug in the caller.
        if (charge.WalletMemberId is not { } memberId
            || WalletRules.MovementOf(charge.Kind, charge.Method) != WalletMovementKind.Charge)
        {
            throw new InvalidOperationException($"Payment {paymentId} is not a charge of a wallet.");
        }

        var member = await db.Members.AsNoTracking()
            .Where(member => member.Id == memberId)
            .Select(member => new { member.FullName, member.PhoneNumber, member.IsActive })
            .SingleAsync(cancellationToken);
        if (!member.IsActive)
        {
            return null;
        }

        var before = await WalletLedger.GetBalanceBeforeAsync(db, memberId, charge.PaidAt, charge.Id, cancellationToken);
        var settled = await PaymentLedger.GetSettledByAsync(db, charge.Id, cancellationToken);
        var text = SmsText.ForWalletCharge(member.FullName, charge.Amount, settled, before + charge.Amount - settled);

        return Notification.ForWalletCharge(memberId, charge.Id, member.PhoneNumber, text);
    }

    /// <summary>Saves the row before its request. <c>false</c> when the charge already has one.</summary>
    private async Task<bool> TryWriteAsync(Notification notification, CancellationToken cancellationToken)
    {
        db.Notifications.Add(notification);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (UniqueConstraintException)
        {
            db.Notifications.Remove(notification);
            return false;
        }
    }

    /// <summary>A failure that may pass is tried again, as in a run, while the tries and the hours last.</summary>
    private async Task<WalletChargeSmsOutcome> SendWithRetriesAsync(Notification notification, CancellationToken cancellationToken)
    {
        var attemptsMade = 1;
        var outcome = await SmsRequest.SendAsync(db, sender, time, notification);

        while (outcome == SmsSendOutcome.RetryableFailure)
        {
            if (retries.NextDelay(attemptsMade, calendar.TimeOfDay(), Kind) is not { } delay)
            {
                notification.GiveUp();
                await db.SaveChangesAsync(CancellationToken.None);
                return WalletChargeSmsOutcome.Failed;
            }

            await Task.Delay(delay, time, cancellationToken);
            attemptsMade++;
            outcome = await SmsRequest.SendAsync(db, sender, time, notification);
        }

        return outcome switch
        {
            SmsSendOutcome.Sent => WalletChargeSmsOutcome.Sent,
            SmsSendOutcome.Unknown => WalletChargeSmsOutcome.Unknown,
            _ => WalletChargeSmsOutcome.Failed,
        };
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "SMS about wallet charge {PaymentId}: {Outcome}")]
    private static partial void LogOutcome(ILogger logger, Guid paymentId, WalletChargeSmsOutcome outcome);
}
