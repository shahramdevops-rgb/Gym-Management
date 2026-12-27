namespace Gym.Application.Notifications;

/// <summary>
/// Names of the database constraints on <c>notifications</c>, so a caller can tell "already sent"
/// apart from any other failure, and the tests can name the constraint they expect.
/// </summary>
public static class NotificationConstraints
{
    /// <summary>
    /// One <c>SubscriptionExpiring</c>, one <c>LowSessions</c>, one <c>SubscriptionReceipt</c> and one
    /// <c>Welcome</c> per subscription (BUSINESS_RULES.md §10).
    /// </summary>
    public const string OnePerSubscriptionAndKind = "ix_notifications_one_per_subscription_and_kind";

    /// <summary>One <c>Birthday</c> per member and Jalali year (BUSINESS_RULES.md §10).</summary>
    public const string OneBirthdayPerMemberAndYear = "ix_notifications_one_birthday_per_member_and_year";

    /// <summary>One <c>PayableDue</c> per cheque or instalment (BUSINESS_RULES.md §10).</summary>
    public const string OnePerPayable = "ix_notifications_one_per_payable";

    public const string OneDailyReportPerDay = "ix_notifications_one_daily_report_per_day";

    /// <summary>One <c>Welcome</c> per member, whichever plan was their first (BUSINESS_RULES.md §10).</summary>
    public const string OneWelcomePerMember = "ix_notifications_one_welcome_per_member";

    /// <summary>
    /// One <c>DebtReminder</c> per member and debt, the debt named by the day of its oldest unpaid sale
    /// (BUSINESS_RULES.md §10 <i>The debt reminder</i>).
    /// </summary>
    public const string OneDebtReminderPerMemberAndDebt = "ix_notifications_one_debt_reminder_per_member_and_debt";

    /// <summary>
    /// One <c>Absence</c> per member and absence, the absence named by the day it counts from
    /// (BUSINESS_RULES.md §10 <i>The absence SMS</i>).
    /// </summary>
    public const string OneAbsencePerMemberAndAbsence = "ix_notifications_one_absence_per_member_and_absence";

    /// <summary>
    /// One <c>WelcomeBack</c> per member and absence, the absence named as for <c>Absence</c>
    /// (BUSINESS_RULES.md §10 <i>The welcome back</i>).
    /// </summary>
    public const string OneWelcomeBackPerMemberAndAbsence = "ix_notifications_one_welcome_back_per_member_and_absence";

    /// <summary>One <c>Broadcast</c> per broadcast and member (BUSINESS_RULES.md §10 <i>The broadcast</i>).</summary>
    public const string OnePerBroadcastAndMember = "ix_notifications_one_per_broadcast_and_member";

    /// <summary>
    /// One <c>TrainerRequest</c> per member, trainer and gym day (BUSINESS_RULES.md §15 <i>A member and
    /// their trainer</i>, task 15.4c): further requests that day show in the app only.
    /// </summary>
    public const string OneTrainerRequestPerMemberTrainerAndDay = "ix_notifications_one_trainer_request_per_member_trainer_and_day";

    /// <summary>
    /// One <c>SessionCancelled</c> per member and trainer's save (BUSINESS_RULES.md §15 <i>Timetable
    /// and attendance</i>, task 15.6c), however many of their sessions it cancelled.
    /// </summary>
    public const string OneSessionCancelledPerMemberAndChange = "ix_notifications_one_session_cancelled_per_member_and_change";

    /// <summary>
    /// One <c>CoachingPeriodEnding</c> per trainer link and last day (BUSINESS_RULES.md §15 <i>The
    /// coaching period</i>, task 15.7n): a «تمدید» or a «ویرایش» that moves the last day earns the new
    /// one its own. Shorter than the kind's name: Postgres cuts a name at 63 characters.
    /// </summary>
    public const string OneCoachingPeriodEndingPerLinkAndLastDay = "ix_notifications_one_period_ending_per_link_and_last_day";

    /// <summary>Each kind fills the ids of its own event and leaves the others empty.</summary>
    public const string EventMatchesKind = "ck_notifications_event_matches_kind";

    /// <summary>
    /// One <c>CoachingWelcome</c> per member, trainer and gym day (BUSINESS_RULES.md §15, task 15.7r):
    /// asking again that day costs nothing more. Shorter than the kind's name, for Postgres's 63.
    /// </summary>
    public const string OneCoachingWelcomePerMemberTrainerAndDay = "ix_notifications_one_coaching_welcome_per_member_trainer_day";

    /// <summary>One <c>RenewalWelcome</c> per member, trainer and gym day, the same (task 15.7r).</summary>
    public const string OneRenewalWelcomePerMemberTrainerAndDay = "ix_notifications_one_renewal_welcome_per_member_trainer_day";

    /// <summary>
    /// One <c>ScheduleRequest</c> per member, trainer and gym day (BUSINESS_RULES.md §15, task 15.6d):
    /// a student who picks again that day reaches the trainer in the app only.
    /// </summary>
    public const string OneScheduleRequestPerMemberTrainerAndDay = "ix_notifications_one_schedule_request_per_member_trainer_day";

    /// <summary>
    /// One <c>TopStudent</c> per member, trainer and month (BUSINESS_RULES.md §15 <i>The month's top
    /// students</i>, task 15.7t); the report date holds the month's first day.
    /// </summary>
    public const string OneTopStudentPerMemberTrainerAndMonth = "ix_notifications_one_top_student_per_member_trainer_month";

    /// <summary>One <c>WalletCharge</c> per charge of a wallet (BUSINESS_RULES.md §18 <i>The SMS for a charge</i>, task 18.3).</summary>
    public const string OnePerWalletCharge = "ix_notifications_one_per_wallet_charge";

    /// <summary>Only a wallet charge's SMS names a payment, and it always does (task 18.3).</summary>
    public const string PaymentOnlyForWalletCharge = "ck_notifications_payment_only_for_wallet_charge";

    /// <summary>
    /// Only the SMS about a coaching request name a trainer, and they always do: the trainer's (task
    /// 15.4c), the member's two (task 15.7r), the trainer's about a student's pick (task 15.6d) and the
    /// month's first student's (task 15.7t).
    /// </summary>
    public const string TrainerOnlyForCoachingRequests = "ck_notifications_trainer_only_for_coaching_requests";

    /// <summary>Only the cancelled session's SMS names a trainer's save, and it always does (task 15.6c).</summary>
    public const string ChangeOnlyForSessionCancelled = "ck_notifications_change_only_for_session_cancelled";

    /// <summary>
    /// Only the coaching period's SMS names a trainer link and a last day, and it always names both
    /// (task 15.7n).
    /// </summary>
    public const string LinkOnlyForCoachingPeriodEnding = "ck_notifications_link_only_for_coaching_period_ending";

    /// <summary>A sent message has the provider's id and the moment it was sent.</summary>
    public const string SentHasProviderId = "ck_notifications_sent_has_provider_id";

    /// <summary>Only a sent message has a delivery.</summary>
    public const string DeliveryOnlyWhenSent = "ck_notifications_delivery_only_when_sent";

    /// <summary>A blocked or cancelled message costs nothing: the provider gave the cost back (BUSINESS_RULES.md §10).</summary>
    public const string RefundedHasNoCost = "ck_notifications_refunded_has_no_cost";

    /// <summary>At most five automatic resends of a cancelled message (BUSINESS_RULES.md §10, task 10.16).</summary>
    public const string AutoResendsInRange = "ck_notifications_auto_resends_in_range";
}
