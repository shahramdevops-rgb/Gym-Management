using System.Globalization;

using Gym.Domain.Notifications;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gym.Infrastructure.Persistence.Configurations;

/// <summary>
/// The <c>sms_settings</c> table: one row, seeded by the migration with everything empty and off
/// (BUSINESS_RULES.md §10 <i>SMS settings</i>). The rules live in <see cref="SmsSettings"/>; the
/// database repeats every one it can check, "on means filled" included.
/// </summary>
public sealed class SmsSettingsConfiguration : IEntityTypeConfiguration<SmsSettings>
{
    // E.164 for an Iranian mobile, what IPhoneNormalizer makes of one: +989 and nine digits.
    private const int PhoneMaxLength = 13;

    // The kinds' column prefixes, as snake_case names them.
    // The coaching period's last days (task 15.7n) has checks of its own, so the older ones stay as
    // the server holds them.
    private static readonly string[] Kinds = ["subscription_expiring", "low_sessions", "birthday", "payable_due", "debt_reminder", "absence"];

    // «جلسات رو به اتمام»'s rows by the plan's size (task 10.17), as their columns name them.
    private static readonly string[] LowSessionsRows = ["small", "medium", "large"];

    public void Configure(EntityTypeBuilder<SmsSettings> builder)
    {
        builder.ToTable("sms_settings", table =>
        {
            // One row, ever: the id is fixed, so a second row cannot be inserted even by hand.
            table.HasCheckConstraint("ck_sms_settings_single_row", $"id = '{SmsSettings.TheId}'");

            table.HasCheckConstraint("ck_sms_settings_subscription_expiring_days", Range("subscription_expiring_days_before", NotificationKind.SubscriptionExpiring));
            // «جلسات رو به اتمام» by the plan's size (task 10.17): three numbers of 1 to 4, and the
            // two plan sizes that divide the rows, the second above the first.
            table.HasCheckConstraint(
                "ck_sms_settings_low_sessions_thresholds",
                string.Join(
                    " AND ",
                    LowSessionsRows.Select(row => $"({Range($"low_sessions_{row}_threshold", NotificationKind.LowSessions)})")));
            table.HasCheckConstraint(
                "ck_sms_settings_low_sessions_plan_max",
                $"(low_sessions_small_plan_max IS NULL OR low_sessions_small_plan_max BETWEEN {LowSessionsSettings.SmallPlanMaxFloor} AND {LowSessionsSettings.SmallPlanMaxCeiling})"
                + $" AND (low_sessions_medium_plan_max IS NULL OR low_sessions_medium_plan_max <= {LowSessionsSettings.MediumPlanMaxCeiling})"
                + " AND (low_sessions_small_plan_max IS NULL OR low_sessions_medium_plan_max IS NULL OR low_sessions_medium_plan_max > low_sessions_small_plan_max)");
            table.HasCheckConstraint("ck_sms_settings_birthday_days", Range("birthday_days_before", NotificationKind.Birthday));
            table.HasCheckConstraint("ck_sms_settings_payable_due_days", Range("payable_due_days_before", NotificationKind.PayableDue));
            table.HasCheckConstraint("ck_sms_settings_debt_reminder_days", Range("debt_reminder_days_after", NotificationKind.DebtReminder));
            table.HasCheckConstraint("ck_sms_settings_absence_days", Range("absence_days_away", NotificationKind.Absence));

            // The debt reminder's minimum amount (task 10.11): 1,000 Toman or more. Two decimal
            // places and the ceiling are the column's own numeric(18,2).
            table.HasCheckConstraint(
                "ck_sms_settings_debt_reminder_min_amount",
                $"debt_reminder_min_amount IS NULL OR debt_reminder_min_amount >= {SmsSettings.DebtReminderMinAmountFloor.ToString(CultureInfo.InvariantCulture)}");

            // 08:00 to 22:00, both included, on a quarter hour with no seconds.
            table.HasCheckConstraint(
                "ck_sms_settings_send_times",
                string.Join(" AND ", Kinds.Select(kind => SendTime($"{kind}_send_time"))));

            table.HasCheckConstraint("ck_sms_settings_owner_phone", "owner_phone IS NULL OR owner_phone ~ '^\\+989[0-9]{9}$'");

            // On means filled (§10): a kind cannot be on with an empty field.
            table.HasCheckConstraint("ck_sms_settings_subscription_expiring_on_means_filled", OnMeansFilled("subscription_expiring", "subscription_expiring_days_before"));
            table.HasCheckConstraint(
                "ck_sms_settings_low_sessions_on_means_filled",
                OnMeansFilled(
                    "low_sessions",
                    "low_sessions_small_threshold",
                    "low_sessions_medium_threshold IS NOT NULL AND low_sessions_large_threshold IS NOT NULL"
                    + " AND low_sessions_small_plan_max IS NOT NULL AND low_sessions_medium_plan_max IS NOT NULL"));
            table.HasCheckConstraint("ck_sms_settings_birthday_on_means_filled", OnMeansFilled("birthday", "birthday_days_before"));
            table.HasCheckConstraint("ck_sms_settings_absence_on_means_filled", OnMeansFilled("absence", "absence_days_away"));

            // The coaching period's last days (task 15.7n): its number is never empty, since the
            // trainer's mark reads it, so on means only that the time is there.
            var (periodMin, periodMax) = SmsSettings.ThresholdRange(NotificationKind.CoachingPeriodEnding);
            table.HasCheckConstraint(
                "ck_sms_settings_coaching_period_ending_days",
                $"coaching_period_ending_days BETWEEN {periodMin} AND {periodMax}");
            table.HasCheckConstraint(
                "ck_sms_settings_coaching_period_ending_send_time", SendTime("coaching_period_ending_send_time"));
            table.HasCheckConstraint(
                "ck_sms_settings_coaching_period_ending_on_means_filled",
                "NOT coaching_period_ending_enabled OR coaching_period_ending_send_time IS NOT NULL");
            table.HasCheckConstraint(
                "ck_sms_settings_payable_due_on_means_filled",
                OnMeansFilled("payable_due", "payable_due_days_before", "owner_phone IS NOT NULL"));

            table.HasCheckConstraint(
                "ck_sms_settings_debt_reminder_on_means_filled",
                OnMeansFilled("debt_reminder", "debt_reminder_days_after", "debt_reminder_min_amount IS NOT NULL"));

            // The daily report (task 10.7) has only a number: on means the number is there.
            table.HasCheckConstraint(
                "ck_sms_settings_daily_report_phone", "daily_report_phone IS NULL OR daily_report_phone ~ '^\\+989[0-9]{9}$'");
            table.HasCheckConstraint(
                "ck_sms_settings_daily_report_on_means_filled", "NOT daily_report_enabled OR daily_report_phone IS NOT NULL");

            // Its time is the Owner's (task 10.17): 08:00 to 23:45, on a quarter hour.
            table.HasCheckConstraint(
                "ck_sms_settings_daily_report_send_time",
                $"daily_report_send_time BETWEEN '{Clock(SmsSettings.EarliestSendTime)}' AND '{Clock(SmsSettings.DailyReportLatestChoice)}'"
                + " AND EXTRACT(MINUTE FROM daily_report_send_time) IN (0, 15, 30, 45) AND EXTRACT(SECOND FROM daily_report_send_time) = 0");
        });

        builder.Property(settings => settings.OwnerPhone).HasMaxLength(PhoneMaxLength);
        builder.Property(settings => settings.DailyReportPhone).HasMaxLength(PhoneMaxLength);
        builder.Property(settings => settings.DebtReminderMinAmount).HasPrecision(18, 2);

        builder.Property(settings => settings.Version).IsRowVersion();

        // An anonymous object, because every setter on the entity is private. Everything starts
        // empty and off: nothing is sent before the Owner decides (§10).
        builder.HasData(new
        {
            Id = SmsSettings.TheId,
            CreatedAt = new DateTimeOffset(2026, 10, 6, 0, 0, 0, TimeSpan.Zero),
            Enabled = false,
            SubscriptionExpiringEnabled = false,
            LowSessionsEnabled = false,
            LowSessionsSmallPlanMax = 8,
            LowSessionsMediumPlanMax = 15,
            BirthdayEnabled = false,
            PayableDueEnabled = false,
            DailyReportEnabled = false,
            DailyReportSendTime = SmsSettings.DefaultDailyReportSendTime,
            SubscriptionReceiptEnabled = false,
            WelcomeEnabled = false,
            WelcomeBackEnabled = false,
            DebtReminderEnabled = false,
            AbsenceEnabled = false,
            BroadcastEnabled = false,
            TrainerRequestEnabled = false,
            SessionCancelledEnabled = false,
            CoachingPeriodEndingEnabled = false,
            CoachingPeriodEndingDays = SmsSettings.DefaultCoachingPeriodEndingDays,
            CoachingWelcomeEnabled = false,
            RenewalWelcomeEnabled = false,
            ScheduleRequestEnabled = false,
            TopStudentEnabled = false,
            WalletChargeEnabled = false,
        });
    }

    private static string Range(string column, NotificationKind kind)
    {
        var (min, max) = SmsSettings.ThresholdRange(kind);

        return $"{column} IS NULL OR {column} BETWEEN {min} AND {max}";
    }

    private static string SendTime(string column) =>
        $"({column} IS NULL OR ({column} BETWEEN '{Clock(SmsSettings.EarliestSendTime)}' AND '{Clock(SmsSettings.LatestSendTime)}'"
        + $" AND EXTRACT(MINUTE FROM {column}) IN (0, 15, 30, 45) AND EXTRACT(SECOND FROM {column}) = 0))";

    private static string Clock(TimeOnly time) => time.ToString("HH:mm", CultureInfo.InvariantCulture);

    private static string OnMeansFilled(string kind, string thresholdColumn, string? extra = null) =>
        $"NOT {kind}_enabled OR ({thresholdColumn} IS NOT NULL AND {kind}_send_time IS NOT NULL"
        + $"{(extra is null ? string.Empty : " AND " + extra)})";
}
