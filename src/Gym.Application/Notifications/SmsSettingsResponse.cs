using Gym.Domain.Notifications;

namespace Gym.Application.Notifications;

/// <param name="Enabled">The switch for every SMS.</param>
/// <param name="OwnerPhone">E.164 (<c>+989…</c>), or <c>null</c> until the Owner enters it.</param>
/// <param name="Version">Sent back with an edit, so an edit made on stale settings is refused.</param>
public sealed record SmsSettingsResponse(
    bool Enabled,
    SmsKindSettings SubscriptionExpiring,
    LowSessionsSettings LowSessions,
    SmsKindSettings Birthday,
    SmsKindSettings PayableDue,
    string? OwnerPhone,
    DailyReportSettingsResponse DailyReport,
    SubscriptionReceiptSettingsResponse SubscriptionReceipt,
    WelcomeSettingsResponse Welcome,
    WelcomeBackSettingsResponse WelcomeBack,
    DebtReminderSettings DebtReminder,
    SmsKindSettings Absence,
    BroadcastSettings Broadcast,
    TrainerRequestSettingsResponse TrainerRequest,
    SessionCancelledSettingsResponse SessionCancelled,
    SmsKindSettings CoachingPeriodEnding,
    CoachingWelcomeSettingsResponse CoachingWelcome,
    CoachingWelcomeSettingsResponse RenewalWelcome,
    TrainerRequestSettingsResponse ScheduleRequest,
    TrainerRequestSettingsResponse TopStudent,
    WalletChargeSettingsResponse WalletCharge,
    uint Version)
{
    public static SmsSettingsResponse From(SmsSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        return new SmsSettingsResponse(
            settings.Enabled,
            settings.For(NotificationKind.SubscriptionExpiring),
            settings.LowSessions,
            settings.For(NotificationKind.Birthday),
            settings.For(NotificationKind.PayableDue),
            settings.OwnerPhone,
            new DailyReportSettingsResponse(settings.DailyReportEnabled, settings.DailyReportPhone, settings.DailyReportSendTime),
            new SubscriptionReceiptSettingsResponse(settings.SubscriptionReceiptEnabled, SmsSettings.MorningSendTime),
            new WelcomeSettingsResponse(settings.WelcomeEnabled, SmsSettings.MorningSendTime),
            new WelcomeBackSettingsResponse(settings.WelcomeBackEnabled, (int)SmsSettings.WelcomeBackDelay.TotalMinutes),
            new DebtReminderSettings(
                settings.DebtReminderEnabled,
                settings.DebtReminderDaysAfter,
                settings.DebtReminderSendTime,
                settings.DebtReminderMinAmount),
            settings.For(NotificationKind.Absence),
            new BroadcastSettings(settings.BroadcastEnabled),
            new TrainerRequestSettingsResponse(settings.TrainerRequestEnabled, SmsSettings.MorningSendTime),
            new SessionCancelledSettingsResponse(settings.SessionCancelledEnabled, SmsSettings.EarliestSendTime, SmsSettings.SessionCancelledDaysAhead),
            settings.For(NotificationKind.CoachingPeriodEnding),
            new CoachingWelcomeSettingsResponse(settings.CoachingWelcomeEnabled, SmsSettings.MorningSendTime),
            new CoachingWelcomeSettingsResponse(settings.RenewalWelcomeEnabled, SmsSettings.MorningSendTime),
            new TrainerRequestSettingsResponse(settings.ScheduleRequestEnabled, SmsSettings.MorningSendTime),
            new TrainerRequestSettingsResponse(settings.TopStudentEnabled, SmsSettings.MorningSendTime),
            new WalletChargeSettingsResponse(settings.WalletChargeEnabled, SmsSettings.MorningSendTime),
            settings.Version);
    }
}
