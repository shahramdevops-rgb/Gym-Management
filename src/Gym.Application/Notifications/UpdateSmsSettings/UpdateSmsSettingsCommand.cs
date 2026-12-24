using Gym.Domain.Notifications;

namespace Gym.Application.Notifications.UpdateSmsSettings;

/// <param name="OwnerPhone">As typed (any digits, <c>09…</c> or <c>+98…</c>); empty clears it.</param>
/// <param name="DailyReport">The daily report's switch, number and time (tasks 10.7 and 10.17).</param>
/// <param name="LowSessions">«جلسات رو به اتمام»: its switch, time and three rows by the plan's size (task 10.17).</param>
/// <param name="SubscriptionReceipt">The receipt's switch (task 10.9).</param>
/// <param name="Welcome">The welcome's switch (task 10.10).</param>
/// <param name="WelcomeBack">The welcome back's switch (task 10.20).</param>
/// <param name="DebtReminder">The debt reminder's switch, days, time and minimum amount (task 10.11).</param>
/// <param name="Absence">The absence SMS's switch, days away and time (task 10.12).</param>
/// <param name="Broadcast">The broadcast's switch (task 10.13).</param>
/// <param name="TrainerRequest">The trainer's SMS switch (task 15.4c).</param>
/// <param name="SessionCancelled">The cancelled session's SMS switch (task 15.6c).</param>
/// <param name="CoachingPeriodEnding">The coaching period's last days: switch, days left (3 to 14, never empty) and time (task 15.7n).</param>
/// <param name="CoachingWelcome">The member's SMS switch after picking a trainer (task 15.7r).</param>
/// <param name="RenewalWelcome">The member's SMS switch after asking for a renewal (task 15.7r).</param>
/// <param name="ScheduleRequest">The trainer's SMS switch after a student picked their sessions (task 15.6d).</param>
/// <param name="TopStudent">The member's SMS switch for coming first in a month (task 15.7t).</param>
/// <param name="WalletCharge">The member's SMS switch for a charge of their wallet at the desk (task 18.3).</param>
/// <param name="Version">The <c>version</c> from the settings as they were read before editing.</param>
public sealed record UpdateSmsSettingsCommand(
    bool Enabled,
    SmsKindSettings SubscriptionExpiring,
    LowSessionsSettings LowSessions,
    SmsKindSettings Birthday,
    SmsKindSettings PayableDue,
    string? OwnerPhone,
    DailyReportSettings DailyReport,
    SubscriptionReceiptSettings SubscriptionReceipt,
    WelcomeSettings Welcome,
    WelcomeBackSettings WelcomeBack,
    DebtReminderSettings DebtReminder,
    SmsKindSettings Absence,
    BroadcastSettings Broadcast,
    TrainerRequestSettings TrainerRequest,
    SessionCancelledSettings SessionCancelled,
    SmsKindSettings CoachingPeriodEnding,
    CoachingWelcomeSettings CoachingWelcome,
    CoachingWelcomeSettings RenewalWelcome,
    TrainerRequestSettings ScheduleRequest,
    TrainerRequestSettings TopStudent,
    WalletChargeSettings WalletCharge,
    uint Version);
