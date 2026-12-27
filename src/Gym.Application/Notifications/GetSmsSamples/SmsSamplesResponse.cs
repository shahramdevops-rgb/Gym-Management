namespace Gym.Application.Notifications.GetSmsSamples;

/// <summary>One kind's message as it reaches the phone, with a sample name and figures.</summary>
/// <param name="Text">Built by <c>SmsText</c>, the code that writes the real message.</param>
/// <param name="Parts">How many SMS parts it takes, each paid for (<c>SmsParts</c>).</param>
public sealed record SmsSample(string Text, int Parts);

/// <summary>
/// Every kind with a fixed wording, as «تنظیمات پیامک» shows it beside the kind's settings
/// (BUSINESS_RULES.md §10 <i>SMS settings</i>). The broadcast is not here: the Owner writes it.
/// The welcome back has its six texts, in the order a member gets them (task 10.20). The trainer's
/// SMS (task 15.4c) names a sample trainer and member; the cancelled session's (task 15.6c) has its
/// two texts, one session and several. The coaching period's (task 15.7n) has 7 days left, the
/// number the settings start at. The member's two after a coaching request (task 15.7r) name the
/// sample member and a sample trainer; the trainer's about a student's pick (task 15.6d) as the
/// trainer's SMS. The month's first student's (task 15.7t) is for the month before today's.
/// The wallet's (task 18.3) is a charge that found money already there, so its two amounts differ.
/// </summary>
public sealed record SmsSamplesResponse(
    SmsSample SubscriptionExpiring,
    SmsSample LowSessions,
    SmsSample Birthday,
    SmsSample PayableDue,
    SmsSample DailyReport,
    SmsSample SubscriptionReceipt,
    SmsSample Welcome,
    IReadOnlyList<SmsSample> WelcomeBack,
    SmsSample DebtReminder,
    SmsSample Absence,
    SmsSample TrainerRequest,
    IReadOnlyList<SmsSample> SessionCancelled,
    SmsSample CoachingPeriodEnding,
    SmsSample CoachingWelcome,
    SmsSample RenewalWelcome,
    SmsSample ScheduleRequest,
    SmsSample TopStudent,
    SmsSample WalletCharge);
