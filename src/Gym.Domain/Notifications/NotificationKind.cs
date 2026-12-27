namespace Gym.Domain.Notifications;

/// <summary>The SMS the gym sends (BUSINESS_RULES.md §10 <i>The four kinds</i>, <i>The daily report</i>, <i>The subscription receipt</i>, <i>The welcome</i>, <i>The debt reminder</i>, <i>The absence SMS</i>, <i>The welcome back</i>, <i>The broadcast</i>; §15 <i>A member and their trainer</i>, <i>Timetable and attendance</i>, <i>The coaching period</i>; §18 <i>The SMS for a charge</i>).</summary>
public enum NotificationKind
{
    /// <summary>To the member: an active subscription's end date is near.</summary>
    SubscriptionExpiring,

    /// <summary>To the member: an active subscription has few sessions left.</summary>
    LowSessions,

    /// <summary>To the member: their birthday, by the Jalali month and day.</summary>
    Birthday,

    /// <summary>To the Owner: a pending cheque or instalment is coming due.</summary>
    PayableDue,

    /// <summary>To the Owner: the day's check-ins, sales and money, every evening at 22:45 (task 10.7).</summary>
    DailyReport,

    /// <summary>To the member: their plan is fully paid (task 10.9), sent at once, not by a daily run.</summary>
    SubscriptionReceipt,

    /// <summary>To the member: their first plan was sold (task 10.10), sent at once, once per member.</summary>
    Welcome,

    /// <summary>To the member: their debt has been owed for a while (task 10.11), once per debt, by a daily run.</summary>
    DebtReminder,

    /// <summary>To the member: they have a usable plan and have not come for a while (task 10.12), once per absence, by a daily run.</summary>
    Absence,

    /// <summary>To the member: the Owner's own text to a group of members (task 10.13), sent at once from its page.</summary>
    Broadcast,

    /// <summary>To the member: their first visit after an absence SMS (task 10.20), half an hour after the check-in, once per absence.</summary>
    WelcomeBack,

    /// <summary>To a trainer: a member picked them on the site (task 15.4c), sent at once, at most one a day per member and trainer.</summary>
    TrainerRequest,

    /// <summary>
    /// To the member: their trainer cancelled a session they were in (task 15.6c), sent at the trainer's
    /// save, one per member and save, only for a date within the next few days.
    /// </summary>
    SessionCancelled,

    /// <summary>
    /// To the member: their coaching period has a few days left (task 15.7n, §15 <i>The coaching
    /// period</i>), by a daily run, once per trainer link and last day.
    /// </summary>
    CoachingPeriodEnding,

    /// <summary>
    /// To the member: they picked a trainer on the site (task 15.7r): the welcome and how the trainer's
    /// confirmation comes, sent at once, at most one a day per member and trainer.
    /// </summary>
    CoachingWelcome,

    /// <summary>
    /// To the member: they asked their trainer for a renewal (task 15.7r), the same as
    /// <see cref="CoachingWelcome"/> for a «درخواست تمدید».
    /// </summary>
    RenewalWelcome,

    /// <summary>
    /// To a trainer: a student picked their own sessions on the site and waits for the trainer to
    /// confirm them (task 15.6d), sent at once, at most one a day per member and trainer.
    /// </summary>
    ScheduleRequest,

    /// <summary>
    /// To a member: they came first among their trainer's students of the Jalali month just over
    /// (task 15.7t, BUSINESS_RULES.md §15 <i>The month's top students</i>), sent the morning the month
    /// is told, at most one per member, trainer and month. Only the first place; the second and third
    /// are told in the app only.
    /// </summary>
    TopStudent,

    /// <summary>
    /// To the member: money was put on their wallet at the desk (task 18.3, BUSINESS_RULES.md §18
    /// <i>The SMS for a charge</i>), sent at once, one per charge.
    /// </summary>
    WalletCharge,
}
