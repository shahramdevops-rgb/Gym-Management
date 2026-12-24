using Gym.Domain.Common;

namespace Gym.Domain.Notifications;

/// <summary>
/// What the gym sends by SMS, and when (BUSINESS_RULES.md §10 <i>SMS settings</i>). The Owner sets it on «تنظیمات پیامک»; the daily jobs (task 10.3) read it.
/// </summary>
/// <remarks>
/// <para>
/// <b>One row.</b> Seeded by the migration with <see cref="TheId"/>, and a check constraint on the id
/// keeps a second one out, like the price list.
/// </para>
/// <para>
/// <b>Empty and off until the Owner decides.</b> Every SMS costs money, so there are no default
/// numbers: a kind is filled in and then turned on, and it cannot be on while a field is empty. A kind
/// that is off may be left half filled or emptied again; whatever is filled must still be in range.
/// One number is the exception: the coaching period's last days (task 15.7n) starts at
/// <see cref="DefaultCoachingPeriodEndingDays"/> and is never empty, since the trainer's mark in
/// «شاگردان من» reads it whether the SMS is on or off (§15 <i>The coaching period</i>).
/// </para>
/// <para>
/// <b>Stored flat.</b> One column per field, so each check constraint reads like the rule it repeats.
/// <see cref="For"/> hands a kind's columns back as one <see cref="SmsKindSettings"/>.
/// </para>
/// </remarks>
public sealed class SmsSettings : Entity
{
    /// <summary>Send times fall on a quarter hour (decided with the developer, task 10.2).</summary>
    public const int SendTimeStepMinutes = 15;

    /// <summary>The id of the one row, seeded by the migration.</summary>
    public static readonly Guid TheId = new("8b2e4f61-3c5a-4d7e-9f10-2a6b8c4d0e5f");

    /// <summary>Nothing is sent before this (Asia/Tehran).</summary>
    public static readonly TimeOnly EarliestSendTime = new(8, 0);

    /// <summary>Nothing is sent after this (Asia/Tehran). 22:00 itself is allowed.</summary>
    public static readonly TimeOnly LatestSendTime = new(22, 0);

    /// <summary>
    /// The daily report's time until the Owner chose one (1405/07/27, task 10.7, when it was fixed in
    /// the code); since task 10.17 it is chosen on the page, and the migration kept this for the row.
    /// </summary>
    public static readonly TimeOnly DefaultDailyReportSendTime = new(22, 45);

    /// <summary>
    /// The latest time the daily report can be set to: the last quarter before midnight, so it is still
    /// about that day (decided with the developer, 1405/08/01, task 10.17).
    /// </summary>
    public static readonly TimeOnly DailyReportLatestChoice = new(23, 45);

    /// <summary>The daily report's hours run until midnight: the last moment of the gym's day.</summary>
    public static readonly TimeOnly DailyReportLatestSendTime = TimeOnly.MaxValue;

    /// <summary>
    /// A receipt for a payment, or a welcome for a sale, made outside the sending hours goes at this
    /// time the next morning, fixed in the code (decided with the developer, 1405/07/27, tasks 10.9
    /// and 10.10).
    /// </summary>
    public static readonly TimeOnly MorningSendTime = new(10, 0);

    /// <summary>
    /// A cancelled session's SMS goes only for a date from today to this many days after it (the
    /// developer, 1405/08/12, task 15.6c); a later one is told in the app only.
    /// </summary>
    public const int SessionCancelledDaysAhead = 7;

    /// <summary>
    /// The coaching period's last days until the Owner changes it (the developer, 1405/08/24, task
    /// 15.7n): the SMS's <i>N</i>, and the trainer's mark in «شاگردان من» from the same day.
    /// </summary>
    public const int DefaultCoachingPeriodEndingDays = 7;

    /// <summary>The coaching period's last days as the kind starts: off, its 7 days, no time.</summary>
    public static readonly SmsKindSettings CoachingPeriodEndingAtStart =
        new(Enabled: false, Threshold: DefaultCoachingPeriodEndingDays, SendTime: null);

    /// <summary>
    /// The welcome back goes this long after the check-in (the developer, 1405/08/04, task 10.20), so
    /// it reaches the member while they are training.
    /// </summary>
    public static readonly TimeSpan WelcomeBackDelay = TimeSpan.FromMinutes(30);

    /// <summary>The smallest minimum amount the debt reminder accepts, in Toman (decided with the developer, task 10.11).</summary>
    public const decimal DebtReminderMinAmountFloor = 1_000m;

    /// <summary>The largest amount a <c>numeric(18,2)</c> column holds, as for every amount (§3).</summary>
    public const decimal DebtReminderMinAmountCeiling = 9_999_999_999_999_999.99m;

    // For EF Core. The row comes from the migration, so no code creates one.
    private SmsSettings()
    {
    }

    /// <summary>The switch for every SMS. Off stops them all, whatever each kind says.</summary>
    public bool Enabled { get; private set; }

    public bool SubscriptionExpiringEnabled { get; private set; }

    /// <summary>Days before the subscription's <c>EndDate</c>, today included.</summary>
    public int? SubscriptionExpiringDaysBefore { get; private set; }

    public TimeOnly? SubscriptionExpiringSendTime { get; private set; }

    public bool LowSessionsEnabled { get; private set; }

    /// <summary>The first row's largest plan (task 10.17): plans of 5 sessions up to this.</summary>
    public int? LowSessionsSmallPlanMax { get; private set; }

    /// <summary>The second row's largest plan: bigger ones are the third row.</summary>
    public int? LowSessionsMediumPlanMax { get; private set; }

    /// <summary>The first row is sent once the sessions left are at most this.</summary>
    public int? LowSessionsSmallThreshold { get; private set; }

    public int? LowSessionsMediumThreshold { get; private set; }

    public int? LowSessionsLargeThreshold { get; private set; }

    public TimeOnly? LowSessionsSendTime { get; private set; }

    public bool BirthdayEnabled { get; private set; }

    /// <summary>Days before the birthday, 1 to 7: never the day itself (task 10.8).</summary>
    public int? BirthdayDaysBefore { get; private set; }

    public TimeOnly? BirthdaySendTime { get; private set; }

    public bool PayableDueEnabled { get; private set; }

    /// <summary>Days before the cheque's or instalment's date; 0 is the day itself.</summary>
    public int? PayableDueDaysBefore { get; private set; }

    public TimeOnly? PayableDueSendTime { get; private set; }

    /// <summary>Where the cheque and instalment reminders go, in E.164 (<c>+989…</c>).</summary>
    public string? OwnerPhone { get; private set; }

    /// <summary>The Owner's report of the day (§10 <i>The daily report</i>). It has no number and no time to choose.</summary>
    public bool DailyReportEnabled { get; private set; }

    /// <summary>
    /// Where the daily report goes, in E.164: its own number, apart from <see cref="OwnerPhone"/>, so
    /// the report can go to someone else (the developer, 1405/07/27).
    /// </summary>
    public string? DailyReportPhone { get; private set; }

    /// <summary>When the daily report goes, chosen by the Owner (task 10.17): 08:00 to 23:45, on a quarter hour.</summary>
    public TimeOnly DailyReportSendTime { get; private set; } = DefaultDailyReportSendTime;

    /// <summary>
    /// The member's receipt when a plan is fully paid (§10 <i>The subscription receipt</i>, task 10.9).
    /// Only a switch: it goes to the member's own number, at once.
    /// </summary>
    public bool SubscriptionReceiptEnabled { get; private set; }

    /// <summary>
    /// The member's welcome when their first plan is sold (§10 <i>The welcome</i>, task 10.10). Only
    /// a switch, like the receipt.
    /// </summary>
    public bool WelcomeEnabled { get; private set; }

    /// <summary>
    /// The member's SMS on their first visit after an absence SMS (§10 <i>The welcome back</i>, task
    /// 10.20). Only a switch, like the welcome.
    /// </summary>
    public bool WelcomeBackEnabled { get; private set; }

    /// <summary>The member's reminder of a debt owed for a while (§10 <i>The debt reminder</i>, task 10.11).</summary>
    public bool DebtReminderEnabled { get; private set; }

    /// <summary>Days since the oldest unpaid sale, 1 to 90: sent once that sale is at least this old.</summary>
    public int? DebtReminderDaysAfter { get; private set; }

    public TimeOnly? DebtReminderSendTime { get; private set; }

    /// <summary>In Toman: only a member whose whole debt is at least this gets the reminder.</summary>
    public decimal? DebtReminderMinAmount { get; private set; }

    /// <summary>The member's SMS when they have stopped coming (§10 <i>The absence SMS</i>, task 10.12).</summary>
    public bool AbsenceEnabled { get; private set; }

    /// <summary>Days away, 7 to 60: sent once the member has not come for at least this many days.</summary>
    public int? AbsenceDaysAway { get; private set; }

    public TimeOnly? AbsenceSendTime { get; private set; }

    /// <summary>
    /// The Owner's broadcast (§10 <i>The broadcast</i>, task 10.13). Only a switch: the text and the
    /// group are chosen each time on its own page.
    /// </summary>
    public bool BroadcastEnabled { get; private set; }

    /// <summary>
    /// The trainer's SMS when a member picks them on the site (§15 <i>A member and their trainer</i>,
    /// task 15.4c). Only a switch, like the welcome: it goes to the trainer's own number, at once.
    /// </summary>
    public bool TrainerRequestEnabled { get; private set; }

    /// <summary>
    /// The student's SMS when their trainer cancels a session they are in (§15 <i>Timetable and
    /// attendance</i>, task 15.6c). Only a switch: it goes at the trainer's save, for a date within
    /// <see cref="SessionCancelledDaysAhead"/> days.
    /// </summary>
    public bool SessionCancelledEnabled { get; private set; }

    /// <summary>
    /// The student's SMS when their coaching period has a few days left (§15 <i>The coaching period</i>,
    /// task 15.7n), by a daily run like the other members' kinds.
    /// </summary>
    public bool CoachingPeriodEndingEnabled { get; private set; }

    /// <summary>
    /// Days left, 3 to 14, the last day counting as one: sent once the coaching has at most this many.
    /// Never empty (<see cref="DefaultCoachingPeriodEndingDays"/> to start): the trainer's mark in
    /// «شاگردان من» shows from the same day, on or off.
    /// </summary>
    public int CoachingPeriodEndingDays { get; private set; } = DefaultCoachingPeriodEndingDays;

    public TimeOnly? CoachingPeriodEndingSendTime { get; private set; }

    /// <summary>
    /// The member's SMS when they pick a trainer on the site (§15 <i>A member and their trainer</i>, task
    /// 15.7r). Only a switch, like the trainer's: it goes to the member's own number, at once.
    /// </summary>
    public bool CoachingWelcomeEnabled { get; private set; }

    /// <summary>
    /// The member's SMS when they ask their trainer for a renewal (§15 <i>The coaching period</i>, task
    /// 15.7r). Only a switch, like <see cref="CoachingWelcomeEnabled"/>.
    /// </summary>
    public bool RenewalWelcomeEnabled { get; private set; }

    /// <summary>
    /// The trainer's SMS when a student picked their own sessions and waits for the trainer to
    /// confirm them (§15 <i>The student picks their sessions</i>, task 15.6d). Only a switch, like
    /// <see cref="TrainerRequestEnabled"/>: it goes to the trainer's own number, at once.
    /// </summary>
    public bool ScheduleRequestEnabled { get; private set; }

    /// <summary>
    /// The member's SMS when they came first among their trainer's students in a month (§15 <i>The
    /// month's top students</i>, task 15.7t). Only a switch: it goes the morning the month is
    /// announced, at 10:00.
    /// </summary>
    public bool TopStudentEnabled { get; private set; }

    /// <summary>
    /// The member's SMS when their wallet is charged at the desk (§18 <i>The SMS for a charge</i>, task 18.3).
    /// Only a switch: it goes to the member's own number, at once.
    /// </summary>
    public bool WalletChargeEnabled { get; private set; }

    /// <summary>Postgres <c>xmin</c>, so a stale edit cannot overwrite a newer one.</summary>
    public uint Version { get; private set; }

    /// <summary>
    /// The window a send time may be chosen in: 08:00–22:00, both included (§10 <i>SMS settings</i>).
    /// The messages themselves follow <see cref="IsWithinSendingHours(NotificationKind, TimeOnly)"/>.
    /// </summary>
    public static bool IsWithinSendingHours(TimeOnly localTime) =>
        localTime >= EarliestSendTime && localTime <= LatestSendTime;

    /// <summary>
    /// Whether a message of this kind may be sent now (§10 <i>Sending</i>): 08:00–22:00, and for the
    /// daily report and the welcome back 08:00 until midnight, so a retry or a missed run can still be made that night.
    /// </summary>
    public static bool IsWithinSendingHours(NotificationKind kind, TimeOnly localTime) =>
        localTime >= EarliestSendTime && localTime <= LatestSendTimeFor(kind);

    /// <summary>The last moment a message of this kind may be sent, a retry included.</summary>
    public static TimeOnly LatestSendTimeFor(NotificationKind kind) =>
        kind is NotificationKind.DailyReport or NotificationKind.WelcomeBack ? DailyReportLatestSendTime : LatestSendTime;

    /// <summary>
    /// When a receipt, a welcome, a trainer's SMS (a request, a student's pick), a member's after a coaching request or a wallet's charge asked for now is
    /// to be sent (§10 <i>The subscription receipt</i>, <i>The welcome</i>; §15; §18): <c>null</c> for at once, within 08:00–22:00; otherwise 10:00 the next
    /// morning, which is the same day before 08:00 and the day after once it is past 22:00. A local
    /// date and time in the gym's zone.
    /// </summary>
    public static DateTime? DeferredToMorning(DateOnly today, TimeOnly localTime)
    {
        if (IsWithinSendingHours(localTime))
        {
            return null;
        }

        var morning = localTime < EarliestSendTime ? today : today.AddDays(1);

        return morning.ToDateTime(MorningSendTime, DateTimeKind.Unspecified);
    }

    /// <summary>
    /// When a cancelled session's SMS asked for now is to be sent (§15 <i>Timetable and attendance</i>,
    /// task 15.6c): <c>null</c> for at once, within 08:00–22:00; otherwise at 08:00, not 10:00, so a
    /// late cancellation reaches the student before a morning session. The same day before 08:00, the
    /// day after once it is past 22:00. A local date and time in the gym's zone.
    /// </summary>
    public static DateTime? DeferredToOpening(DateOnly today, TimeOnly localTime)
    {
        if (IsWithinSendingHours(localTime))
        {
            return null;
        }

        var morning = localTime < EarliestSendTime ? today : today.AddDays(1);

        return morning.ToDateTime(EarliestSendTime, DateTimeKind.Unspecified);
    }

    /// <summary>
    /// When the welcome back for a check-in goes (§10 <i>The welcome back</i>): half an hour after it,
    /// and not before 08:00 that day; <c>null</c> when that falls after midnight, since the next day
    /// it would no longer be about coming back today. A local date and time in the gym's zone.
    /// </summary>
    /// <param name="checkInDay">The gym's day of the check-in.</param>
    /// <param name="checkInTime">The gym's time of day of the check-in.</param>
    public static DateTime? WelcomeBackAt(DateOnly checkInDay, TimeOnly checkInTime)
    {
        var due = checkInTime.ToTimeSpan() + WelcomeBackDelay;
        if (due > DailyReportLatestSendTime.ToTimeSpan())
        {
            return null;
        }

        var at = TimeOnly.FromTimeSpan(due) < EarliestSendTime ? EarliestSendTime : TimeOnly.FromTimeSpan(due);

        return checkInDay.ToDateTime(at, DateTimeKind.Unspecified);
    }

    /// <summary>The smallest and largest number each kind accepts (§10, the settings table).</summary>
    public static (int Min, int Max) ThresholdRange(NotificationKind kind) => kind switch
    {
        NotificationKind.SubscriptionExpiring => (1, 30),
        NotificationKind.LowSessions => (LowSessionsSettings.MinThreshold, LowSessionsSettings.MaxThreshold),
        NotificationKind.Birthday => (1, 7),
        NotificationKind.PayableDue => (0, 30),
        NotificationKind.DebtReminder => (1, 90),
        NotificationKind.Absence => (7, 60),
        NotificationKind.CoachingPeriodEnding => (3, 14),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "No range is set for this kind."),
    };

    /// <summary>«جلسات رو به اتمام» with its three rows (task 10.17).</summary>
    public LowSessionsSettings LowSessions => new(
        LowSessionsEnabled,
        LowSessionsSmallPlanMax,
        LowSessionsMediumPlanMax,
        LowSessionsSmallThreshold,
        LowSessionsMediumThreshold,
        LowSessionsLargeThreshold,
        LowSessionsSendTime);

    /// <summary>One kind's settings, as the page and the daily job see them.</summary>
    public SmsKindSettings For(NotificationKind kind) => kind switch
    {
        NotificationKind.SubscriptionExpiring => new(
            SubscriptionExpiringEnabled, SubscriptionExpiringDaysBefore, SubscriptionExpiringSendTime),
        // Its numbers are a row each, by the plan's size: <see cref="LowSessions"/>.
        NotificationKind.LowSessions => new(
            LowSessionsEnabled, Threshold: null, LowSessionsSendTime),
        NotificationKind.Birthday => new(
            BirthdayEnabled, BirthdayDaysBefore, BirthdaySendTime),
        NotificationKind.PayableDue => new(
            PayableDueEnabled, PayableDueDaysBefore, PayableDueSendTime),

        // Its minimum amount is a field of its own (DebtReminderMinAmount), outside this record.
        NotificationKind.DebtReminder => new(
            DebtReminderEnabled, DebtReminderDaysAfter, DebtReminderSendTime),
        NotificationKind.Absence => new(
            AbsenceEnabled, AbsenceDaysAway, AbsenceSendTime),
        NotificationKind.CoachingPeriodEnding => new(
            CoachingPeriodEndingEnabled, CoachingPeriodEndingDays, CoachingPeriodEndingSendTime),

        // No number; its time is chosen like any other kind's (task 10.17), from 08:00 to 23:45.
        NotificationKind.DailyReport => new(
            DailyReportEnabled, Threshold: null, DailyReportSendTime),

        // Sent at each payment, not by a daily run: no send time, so no run is scheduled for it.
        NotificationKind.SubscriptionReceipt => new(
            SubscriptionReceiptEnabled, Threshold: null, SendTime: null),
        NotificationKind.Welcome => new(
            WelcomeEnabled, Threshold: null, SendTime: null),

        // Sent half an hour after a check-in, not by a daily run.
        NotificationKind.WelcomeBack => new(
            WelcomeBackEnabled, Threshold: null, SendTime: null),

        // Sent from its own page, never by a daily run.
        NotificationKind.Broadcast => new(
            BroadcastEnabled, Threshold: null, SendTime: null),

        // Sent at each request on the site, not by a daily run.
        NotificationKind.TrainerRequest => new(
            TrainerRequestEnabled, Threshold: null, SendTime: null),

        // Sent at the trainer's save on the site, not by a daily run.
        NotificationKind.SessionCancelled => new(
            SessionCancelledEnabled, Threshold: null, SendTime: null),

        // Sent at the member's request on the site, not by a daily run.
        NotificationKind.CoachingWelcome => new(
            CoachingWelcomeEnabled, Threshold: null, SendTime: null),
        NotificationKind.RenewalWelcome => new(
            RenewalWelcomeEnabled, Threshold: null, SendTime: null),

        // Sent at the student's pick on the site, not by a daily run.
        NotificationKind.ScheduleRequest => new(
            ScheduleRequestEnabled, Threshold: null, SendTime: null),

        // Queued by the month's announcement, not by a daily run.
        NotificationKind.TopStudent => new(
            TopStudentEnabled, Threshold: null, SendTime: null),

        // Sent at each charge at the desk, not by a daily run.
        NotificationKind.WalletCharge => new(
            WalletChargeEnabled, Threshold: null, SendTime: null),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown notification kind."),
    };

    /// <summary>
    /// Saves the whole page at once. Every field is checked first and nothing changes on a refusal, so
    /// a half-saved page never exists.
    /// </summary>
    /// <param name="ownerPhone">Already normalized to E.164 by the caller, or <c>null</c>.</param>
    /// <param name="dailyReportPhone">The same, for the daily report.</param>
    /// <param name="dailyReportSendTime">When the daily report goes (task 10.17): 08:00 to 23:45, on a quarter hour.</param>
    /// <param name="lowSessions">«جلسات رو به اتمام» with its three rows by the plan's size (task 10.17).</param>
    /// <param name="subscriptionReceiptEnabled">The receipt's switch: it has nothing to fill in.</param>
    /// <param name="welcomeEnabled">The welcome's switch: nothing to fill in either.</param>
    /// <param name="welcomeBackEnabled">The welcome back's switch: nothing to fill in (task 10.20).</param>
    /// <param name="debtReminder">The debt reminder's switch, days and time; its minimum amount comes apart.</param>
    /// <param name="absence">The absence SMS's switch, days and time (task 10.12).</param>
    /// <param name="broadcastEnabled">The broadcast's switch: nothing to fill in (task 10.13).</param>
    /// <param name="trainerRequestEnabled">The trainer's SMS switch: nothing to fill in (task 15.4c).</param>
    /// <param name="sessionCancelledEnabled">The cancelled session's SMS switch: nothing to fill in (task 15.6c).</param>
    /// <param name="coachingPeriodEnding">The coaching period's last days: switch, days (never empty) and time (task 15.7n).</param>
    /// <param name="coachingWelcomeEnabled">The member's SMS after picking a trainer: a switch only (task 15.7r).</param>
    /// <param name="renewalWelcomeEnabled">The member's SMS after asking for a renewal: a switch only (task 15.7r).</param>
    /// <param name="scheduleRequestEnabled">The trainer's SMS after a student picked their sessions: a switch only (task 15.6d).</param>
    /// <param name="topStudentEnabled">The member's SMS for coming first in a month: a switch only (task 15.7t).</param>
    /// <param name="walletChargeEnabled">The member's SMS for a charge of their wallet at the desk: a switch only (task 18.3).</param>
    public Result Update(
        bool enabled,
        SmsKindSettings subscriptionExpiring,
        LowSessionsSettings lowSessions,
        SmsKindSettings birthday,
        SmsKindSettings payableDue,
        string? ownerPhone,
        bool dailyReportEnabled,
        string? dailyReportPhone,
        TimeOnly dailyReportSendTime,
        bool subscriptionReceiptEnabled,
        bool welcomeEnabled,
        bool welcomeBackEnabled,
        SmsKindSettings debtReminder,
        decimal? debtReminderMinAmount,
        SmsKindSettings absence,
        bool broadcastEnabled,
        bool trainerRequestEnabled,
        bool sessionCancelledEnabled,
        SmsKindSettings coachingPeriodEnding,
        bool coachingWelcomeEnabled,
        bool renewalWelcomeEnabled,
        bool scheduleRequestEnabled,
        bool topStudentEnabled,
        bool walletChargeEnabled)
    {
        ArgumentNullException.ThrowIfNull(subscriptionExpiring);
        ArgumentNullException.ThrowIfNull(lowSessions);
        ArgumentNullException.ThrowIfNull(birthday);
        ArgumentNullException.ThrowIfNull(payableDue);
        ArgumentNullException.ThrowIfNull(debtReminder);
        ArgumentNullException.ThrowIfNull(absence);
        ArgumentNullException.ThrowIfNull(coachingPeriodEnding);

        var phone = Normalized(ownerPhone, nameof(ownerPhone));
        var reportPhone = Normalized(dailyReportPhone, nameof(dailyReportPhone));

        var error = Check(NotificationKind.SubscriptionExpiring, subscriptionExpiring, phone)
            ?? CheckLowSessions(lowSessions)
            ?? Check(NotificationKind.Birthday, birthday, phone)
            ?? Check(NotificationKind.PayableDue, payableDue, phone)
            ?? CheckDailyReportComplete(dailyReportEnabled, reportPhone)
            ?? CheckDailyReportSendTime(dailyReportSendTime)
            ?? CheckThreshold(NotificationKind.DebtReminder, debtReminder.Threshold)
            ?? CheckSendTime(debtReminder.SendTime)
            ?? CheckDebtReminderMinAmount(debtReminderMinAmount)
            ?? CheckDebtReminderComplete(debtReminder, debtReminderMinAmount)
            ?? Check(NotificationKind.Absence, absence, phone)
            ?? Check(NotificationKind.CoachingPeriodEnding, coachingPeriodEnding, phone);

        // CheckThreshold already refuses an empty number for the period's last days; the pattern
        // only names the checked value.
        if (error is not null || coachingPeriodEnding.Threshold is not { } periodEndingDays)
        {
            return Result.Failure(error ?? SmsSettingsErrors.CoachingPeriodEndingDaysOutOfRange);
        }

        Enabled = enabled;

        SubscriptionExpiringEnabled = subscriptionExpiring.Enabled;
        SubscriptionExpiringDaysBefore = subscriptionExpiring.Threshold;
        SubscriptionExpiringSendTime = subscriptionExpiring.SendTime;

        LowSessionsEnabled = lowSessions.Enabled;
        LowSessionsSmallPlanMax = lowSessions.SmallPlanMax;
        LowSessionsMediumPlanMax = lowSessions.MediumPlanMax;
        LowSessionsSmallThreshold = lowSessions.SmallThreshold;
        LowSessionsMediumThreshold = lowSessions.MediumThreshold;
        LowSessionsLargeThreshold = lowSessions.LargeThreshold;
        LowSessionsSendTime = lowSessions.SendTime;

        BirthdayEnabled = birthday.Enabled;
        BirthdayDaysBefore = birthday.Threshold;
        BirthdaySendTime = birthday.SendTime;

        PayableDueEnabled = payableDue.Enabled;
        PayableDueDaysBefore = payableDue.Threshold;
        PayableDueSendTime = payableDue.SendTime;

        OwnerPhone = phone;

        DailyReportEnabled = dailyReportEnabled;
        DailyReportPhone = reportPhone;
        DailyReportSendTime = dailyReportSendTime;

        SubscriptionReceiptEnabled = subscriptionReceiptEnabled;
        WelcomeEnabled = welcomeEnabled;
        WelcomeBackEnabled = welcomeBackEnabled;

        DebtReminderEnabled = debtReminder.Enabled;
        DebtReminderDaysAfter = debtReminder.Threshold;
        DebtReminderSendTime = debtReminder.SendTime;
        DebtReminderMinAmount = debtReminderMinAmount;

        AbsenceEnabled = absence.Enabled;
        AbsenceDaysAway = absence.Threshold;
        AbsenceSendTime = absence.SendTime;

        BroadcastEnabled = broadcastEnabled;
        TrainerRequestEnabled = trainerRequestEnabled;
        SessionCancelledEnabled = sessionCancelledEnabled;

        CoachingPeriodEndingEnabled = coachingPeriodEnding.Enabled;
        CoachingPeriodEndingDays = periodEndingDays;
        CoachingPeriodEndingSendTime = coachingPeriodEnding.SendTime;

        CoachingWelcomeEnabled = coachingWelcomeEnabled;
        RenewalWelcomeEnabled = renewalWelcomeEnabled;
        ScheduleRequestEnabled = scheduleRequestEnabled;
        TopStudentEnabled = topStudentEnabled;
        WalletChargeEnabled = walletChargeEnabled;

        return Result.Success();
    }

    // ---- The checks, shared with the Application validator so the form hears the same answer ----

    /// <summary>
    /// An empty number is allowed (the kind may be off); a filled one must be in the kind's range. The
    /// coaching period's last days is never empty (task 15.7n): the trainer's mark reads it.
    /// </summary>
    public static Error? CheckThreshold(NotificationKind kind, int? threshold)
    {
        if (threshold is null)
        {
            return kind == NotificationKind.CoachingPeriodEnding ? SmsSettingsErrors.CoachingPeriodEndingDaysOutOfRange : null;
        }

        var (min, max) = ThresholdRange(kind);
        if (threshold >= min && threshold <= max)
        {
            return null;
        }

        return kind switch
        {
            NotificationKind.SubscriptionExpiring => SmsSettingsErrors.SubscriptionExpiringDaysOutOfRange,
            NotificationKind.LowSessions => SmsSettingsErrors.LowSessionsOutOfRange,
            NotificationKind.Birthday => SmsSettingsErrors.BirthdayDaysOutOfRange,
            NotificationKind.DebtReminder => SmsSettingsErrors.DebtReminderDaysOutOfRange,
            NotificationKind.Absence => SmsSettingsErrors.AbsenceDaysOutOfRange,
            NotificationKind.CoachingPeriodEnding => SmsSettingsErrors.CoachingPeriodEndingDaysOutOfRange,
            _ => SmsSettingsErrors.PayableDueDaysOutOfRange,
        };
    }

    /// <summary>Between 08:00 and 22:00, both included, on a quarter hour with no seconds.</summary>
    public static Error? CheckSendTime(TimeOnly? sendTime)
    {
        if (sendTime is not { } time)
        {
            return null;
        }

        return IsWithinSendingHours(time) && IsOnQuarter(time) ? null : SmsSettingsErrors.SendTimeOutOfRange;
    }

    /// <summary>A kind that is on has every field filled; the cheque reminders also need the Owner's number.</summary>
    public static Error? CheckComplete(NotificationKind kind, SmsKindSettings settings, string? ownerPhone)
    {
        ArgumentNullException.ThrowIfNull(settings);

        if (!settings.Enabled)
        {
            return null;
        }

        var filled = settings.IsFilled()
            && (kind != NotificationKind.PayableDue || !string.IsNullOrWhiteSpace(ownerPhone));

        return filled ? null : SmsSettingsErrors.SettingsIncomplete;
    }

    /// <summary>The daily report has only a number to fill: on means the number is there.</summary>
    public static Error? CheckDailyReportComplete(bool enabled, string? phone) =>
        !enabled || !string.IsNullOrWhiteSpace(phone) ? null : SmsSettingsErrors.SettingsIncomplete;

    /// <summary>
    /// The daily report's time (task 10.17): 08:00 to 23:45 on a quarter hour, so it is always that
    /// same day, and its retries still fit before midnight.
    /// </summary>
    public static Error? CheckDailyReportSendTime(TimeOnly sendTime) =>
        sendTime >= EarliestSendTime && sendTime <= DailyReportLatestChoice && IsOnQuarter(sendTime)
            ? null
            : SmsSettingsErrors.DailyReportSendTimeOutOfRange;

    /// <summary>The first row's largest plan: 5 to 29, so the second row has room.</summary>
    public static Error? CheckLowSessionsSmallPlanMax(int? smallPlanMax) =>
        smallPlanMax is null
        || (smallPlanMax >= LowSessionsSettings.SmallPlanMaxFloor && smallPlanMax <= LowSessionsSettings.SmallPlanMaxCeiling)
            ? null
            : SmsSettingsErrors.LowSessionsSmallPlanMaxOutOfRange;

    /// <summary>The second row's largest plan: above the first row's, and at most 30.</summary>
    public static Error? CheckLowSessionsMediumPlanMax(int? smallPlanMax, int? mediumPlanMax)
    {
        if (mediumPlanMax is not { } medium)
        {
            return null;
        }

        var floor = (smallPlanMax ?? LowSessionsSettings.SmallPlanMaxFloor) + 1;

        return medium >= floor && medium <= LowSessionsSettings.MediumPlanMaxCeiling
            ? null
            : SmsSettingsErrors.LowSessionsMediumPlanMaxOutOfRange;
    }

    /// <summary>On means the two plan sizes, the three numbers and the time are all there.</summary>
    public static Error? CheckLowSessionsComplete(LowSessionsSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        return !settings.Enabled || settings.IsFilled() ? null : SmsSettingsErrors.SettingsIncomplete;
    }

    /// <summary>
    /// An empty minimum amount is allowed (the kind may be off); a filled one is 1,000 Toman or more,
    /// with at most 2 decimal places, refused rather than rounded (§3).
    /// </summary>
    public static Error? CheckDebtReminderMinAmount(decimal? minAmount)
    {
        if (minAmount is not { } amount)
        {
            return null;
        }

        var inRange = amount >= DebtReminderMinAmountFloor && amount <= DebtReminderMinAmountCeiling;

        return inRange && decimal.Round(amount, 2) == amount ? null : SmsSettingsErrors.DebtReminderMinAmountOutOfRange;
    }

    /// <summary>The debt reminder on means its days, its time and its minimum amount are all there.</summary>
    public static Error? CheckDebtReminderComplete(SmsKindSettings settings, decimal? minAmount)
    {
        ArgumentNullException.ThrowIfNull(settings);

        return !settings.Enabled || (settings.IsFilled() && minAmount is not null)
            ? null
            : SmsSettingsErrors.SettingsIncomplete;
    }

    private static string? Normalized(string? phone, string parameterName)
    {
        var value = string.IsNullOrWhiteSpace(phone) ? null : phone;
        if (value is not null && !IsIranianMobile(value))
        {
            // A caller that skipped IPhoneNormalizer is a bug, not bad input from a user.
            throw new ArgumentException("A number must already be normalized to E.164.", parameterName);
        }

        return value;
    }

    private static bool IsOnQuarter(TimeOnly time) =>
        time.Minute % SendTimeStepMinutes == 0 && time.Second == 0 && time.Millisecond == 0
        && time.Microsecond == 0 && time.Nanosecond == 0;

    private static Error? CheckLowSessions(LowSessionsSettings settings) =>
        CheckLowSessionsSmallPlanMax(settings.SmallPlanMax)
        ?? CheckLowSessionsMediumPlanMax(settings.SmallPlanMax, settings.MediumPlanMax)
        ?? CheckThreshold(NotificationKind.LowSessions, settings.SmallThreshold)
        ?? CheckThreshold(NotificationKind.LowSessions, settings.MediumThreshold)
        ?? CheckThreshold(NotificationKind.LowSessions, settings.LargeThreshold)
        ?? CheckSendTime(settings.SendTime)
        ?? CheckLowSessionsComplete(settings);

    private static Error? Check(NotificationKind kind, SmsKindSettings settings, string? ownerPhone) =>
        CheckThreshold(kind, settings.Threshold)
        ?? CheckSendTime(settings.SendTime)
        ?? CheckComplete(kind, settings, ownerPhone);

    /// <summary>What <c>IPhoneNormalizer</c> makes of an Iranian mobile: <c>+989</c> and nine digits.</summary>
    private static bool IsIranianMobile(string phone) =>
        phone.Length == 13 && phone.StartsWith("+989", StringComparison.Ordinal) && phone[1..].All(char.IsAsciiDigit);
}
