using Gym.Application.Notifications;
using Gym.Domain.Coaching;
using Gym.Domain.Members;
using Gym.Domain.Notifications;
using Gym.Domain.Payables;
using Gym.Domain.Payments;
using Gym.Domain.Subscriptions;
using Gym.Domain.Trainers;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Gym.Infrastructure.Persistence.Configurations;

/// <summary>
/// The <c>notifications</c> table: one row per SMS (BUSINESS_RULES.md §10). The unique indexes are
/// what make "the same message is never paid for twice" true: the row is written before the SMS is
/// sent, and a second row for the same event cannot be written at all.
/// </summary>
public sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("notifications", table =>
        {
            table.HasCheckConstraint(
                "ck_notifications_kind",
                "kind IN ('SubscriptionExpiring', 'LowSessions', 'Birthday', 'PayableDue', 'DailyReport', 'SubscriptionReceipt', 'Welcome', 'DebtReminder', 'Absence', 'Broadcast', 'WelcomeBack', 'TrainerRequest', 'SessionCancelled', 'CoachingPeriodEnding', 'CoachingWelcome', 'RenewalWelcome', 'ScheduleRequest', 'TopStudent', 'WalletCharge')");
            table.HasCheckConstraint(
                "ck_notifications_status",
                "status IN ('Pending', 'Sent', 'Failed', 'Unknown')");
            table.HasCheckConstraint(
                "ck_notifications_delivery",
                "delivery IS NULL OR delivery IN ('Delivered', 'NotDelivered', 'BlockedByReceiver', 'Cancelled')");
            table.HasCheckConstraint("ck_notifications_recipient_not_blank", "btrim(recipient) <> ''");
            table.HasCheckConstraint("ck_notifications_text_not_blank", "btrim(text) <> ''");
            table.HasCheckConstraint("ck_notifications_attempts_not_negative", "attempts >= 0");
            table.HasCheckConstraint("ck_notifications_cost_not_negative", "cost_rial IS NULL OR cost_rial >= 0");

            // Each kind names its own event and nothing else, so the unique indexes below always see
            // the ids they are built on. The IS NOT NULLs are needed: a check that comes out NULL
            // counts as passed in Postgres.
            table.HasCheckConstraint(
                NotificationConstraints.EventMatchesKind,
                "(kind IN ('SubscriptionExpiring', 'LowSessions', 'SubscriptionReceipt', 'Welcome') AND member_id IS NOT NULL " +
                "AND subscription_id IS NOT NULL AND payable_id IS NULL AND jalali_year IS NULL AND report_date IS NULL " +
                "AND debt_since IS NULL AND absent_since IS NULL AND broadcast_id IS NULL) OR " +
                "(kind = 'Birthday' AND member_id IS NOT NULL AND jalali_year IS NOT NULL " +
                "AND subscription_id IS NULL AND payable_id IS NULL AND report_date IS NULL AND debt_since IS NULL " +
                "AND absent_since IS NULL AND broadcast_id IS NULL) OR " +
                "(kind = 'PayableDue' AND payable_id IS NOT NULL " +
                "AND member_id IS NULL AND subscription_id IS NULL AND jalali_year IS NULL AND report_date IS NULL " +
                "AND debt_since IS NULL AND absent_since IS NULL AND broadcast_id IS NULL) OR " +
                "(kind = 'DailyReport' AND report_date IS NOT NULL " +
                "AND member_id IS NULL AND subscription_id IS NULL AND payable_id IS NULL AND jalali_year IS NULL " +
                "AND debt_since IS NULL AND absent_since IS NULL AND broadcast_id IS NULL) OR " +
                "(kind = 'DebtReminder' AND member_id IS NOT NULL AND debt_since IS NOT NULL " +
                "AND subscription_id IS NULL AND payable_id IS NULL AND jalali_year IS NULL AND report_date IS NULL " +
                "AND absent_since IS NULL AND broadcast_id IS NULL) OR " +
                "(kind IN ('Absence', 'WelcomeBack') AND member_id IS NOT NULL AND absent_since IS NOT NULL " +
                "AND subscription_id IS NULL AND payable_id IS NULL AND jalali_year IS NULL AND report_date IS NULL " +
                "AND debt_since IS NULL AND broadcast_id IS NULL) OR " +
                "(kind = 'Broadcast' AND member_id IS NOT NULL AND broadcast_id IS NOT NULL " +
                "AND subscription_id IS NULL AND payable_id IS NULL AND jalali_year IS NULL AND report_date IS NULL " +
                "AND debt_since IS NULL AND absent_since IS NULL) OR " +
                "(kind IN ('TrainerRequest', 'CoachingWelcome', 'RenewalWelcome', 'ScheduleRequest', 'TopStudent') AND member_id IS NOT NULL AND report_date IS NOT NULL " +
                "AND subscription_id IS NULL AND payable_id IS NULL AND jalali_year IS NULL " +
                "AND debt_since IS NULL AND absent_since IS NULL AND broadcast_id IS NULL) OR " +
                "(kind IN ('SessionCancelled', 'WalletCharge') AND member_id IS NOT NULL " +
                "AND subscription_id IS NULL AND payable_id IS NULL AND jalali_year IS NULL AND report_date IS NULL " +
                "AND debt_since IS NULL AND absent_since IS NULL AND broadcast_id IS NULL) OR " +
                "(kind = 'CoachingPeriodEnding' AND member_id IS NOT NULL " +
                "AND subscription_id IS NULL AND payable_id IS NULL AND jalali_year IS NULL AND report_date IS NULL " +
                "AND debt_since IS NULL AND absent_since IS NULL AND broadcast_id IS NULL)");

            // Task 15.4c: the trainer's SMS always names its trainer, and so do the member's two after
            // a coaching request (task 15.7r) and the month's first student's (task 15.7t); no other
            // kind does. Apart from the check above, so the rows written before it need nothing new.
            table.HasCheckConstraint(
                NotificationConstraints.TrainerOnlyForCoachingRequests,
                "(kind IN ('TrainerRequest', 'CoachingWelcome', 'RenewalWelcome', 'ScheduleRequest', 'TopStudent')) = (trainer_id IS NOT NULL)");

            // Task 15.6c: the cancelled session's SMS always names the trainer's save, and no other
            // kind does. Apart from the check above, for the same reason.
            table.HasCheckConstraint(
                NotificationConstraints.ChangeOnlyForSessionCancelled,
                "(kind = 'SessionCancelled') = (timetable_change_id IS NOT NULL)");

            // Task 15.7n: the coaching period's SMS always names its link and last day, and no other
            // kind names either. Apart from the check above, for the same reason.
            table.HasCheckConstraint(
                NotificationConstraints.LinkOnlyForCoachingPeriodEnding,
                "(kind = 'CoachingPeriodEnding') = (trainer_link_id IS NOT NULL) " +
                "AND (kind = 'CoachingPeriodEnding') = (period_ends_on IS NOT NULL)");

            // Task 18.3: the wallet's SMS always names its charge, and no other kind does. Apart from
            // the check above, for the same reason.
            table.HasCheckConstraint(
                NotificationConstraints.PaymentOnlyForWalletCharge,
                "(kind = 'WalletCharge') = (payment_id IS NOT NULL)");

            table.HasCheckConstraint(
                NotificationConstraints.SentHasProviderId,
                "status <> 'Sent' OR (provider_message_id IS NOT NULL AND sent_at IS NOT NULL AND cost_rial IS NOT NULL)");
            table.HasCheckConstraint(
                NotificationConstraints.DeliveryOnlyWhenSent,
                "delivery IS NULL OR status = 'Sent'");

            // §10 Sending: the provider gives the cost back for a blocked or cancelled message.
            table.HasCheckConstraint(
                NotificationConstraints.RefundedHasNoCost,
                "delivery IS NULL OR delivery NOT IN ('BlockedByReceiver', 'Cancelled') OR cost_rial = 0");

            // §10 Sending (task 10.16): a cancelled message is resent by itself at most this many times.
            table.HasCheckConstraint(
                NotificationConstraints.AutoResendsInRange,
                $"auto_resends BETWEEN 0 AND {Notification.MaxAutoResends}");
        });

        builder.Property(notification => notification.Kind).HasConversion<string>().HasMaxLength(30);
        builder.Property(notification => notification.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(notification => notification.Delivery).HasConversion<string>().HasMaxLength(20);

        builder.Property(notification => notification.Recipient).HasMaxLength(Notification.RecipientMaxLength).IsRequired();
        builder.Property(notification => notification.Text).HasMaxLength(Notification.TextMaxLength).IsRequired();

        // Rial as the provider reports it, in a money column like every other amount.
        builder.Property(notification => notification.CostRial).HasPrecision(18, 2);

        // Restrict: members, subscriptions and payables are never deleted, and a message about one
        // must not disappear with it.
        builder.HasOne<Member>().WithMany().HasForeignKey(notification => notification.MemberId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Subscription>().WithMany().HasForeignKey(notification => notification.SubscriptionId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Payable>().WithMany().HasForeignKey(notification => notification.PayableId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<SmsBroadcast>().WithMany().HasForeignKey(notification => notification.BroadcastId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Trainer>().WithMany().HasForeignKey(notification => notification.TrainerId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<TrainerLink>().WithMany().HasForeignKey(notification => notification.TrainerLinkId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Payment>().WithMany().HasForeignKey(notification => notification.PaymentId).OnDelete(DeleteBehavior.Restrict);

        // Each event once (BUSINESS_RULES.md §10). The kind is in the first index because a
        // subscription can get each of its kinds (running out, few sessions, receipt, welcome) once.
        builder.HasIndex(notification => new { notification.SubscriptionId, notification.Kind })
            .IsUnique()
            .HasFilter("subscription_id IS NOT NULL")
            .HasDatabaseName(NotificationConstraints.OnePerSubscriptionAndKind);

        builder.HasIndex(notification => new { notification.MemberId, notification.JalaliYear })
            .IsUnique()
            .HasFilter("kind = 'Birthday'")
            .HasDatabaseName(NotificationConstraints.OneBirthdayPerMemberAndYear);

        builder.HasIndex(notification => notification.PayableId)
            .IsUnique()
            .HasFilter("payable_id IS NOT NULL")
            .HasDatabaseName(NotificationConstraints.OnePerPayable);

        builder.HasIndex(notification => notification.ReportDate)
            .IsUnique()
            .HasFilter("kind = 'DailyReport'")
            .HasDatabaseName(NotificationConstraints.OneDailyReportPerDay);

        // The welcome names its plan, but it is once per member: a first plan cancelled after its
        // welcome went out does not earn the next plan a second one.
        builder.HasIndex(notification => notification.MemberId)
            .IsUnique()
            .HasFilter("kind = 'Welcome'")
            .HasDatabaseName(NotificationConstraints.OneWelcomePerMember);

        // Once per debt (task 10.11): a debt is named by its member and the day its oldest unpaid
        // sale was recorded. A debt that builds after everything before was paid begins later.
        builder.HasIndex(notification => new { notification.MemberId, notification.DebtSince })
            .IsUnique()
            .HasFilter("kind = 'DebtReminder'")
            .HasDatabaseName(NotificationConstraints.OneDebtReminderPerMemberAndDebt);

        // Once per absence (task 10.12): an absence is named by its member and the day it counts
        // from (the last visit, or the plan's start). Coming again starts a later one.
        // Named, because the welcome back has an index on the same columns (task 10.20).
        builder.HasIndex(
                notification => new { notification.MemberId, notification.AbsentSince },
                NotificationConstraints.OneAbsencePerMemberAndAbsence)
            .IsUnique()
            .HasFilter("kind = 'Absence'")
            .HasDatabaseName(NotificationConstraints.OneAbsencePerMemberAndAbsence);

        // Once per absence too (task 10.20): the member's first visit after its absence SMS earns
        // one, named by the same day.
        builder.HasIndex(
                notification => new { notification.MemberId, notification.AbsentSince },
                NotificationConstraints.OneWelcomeBackPerMemberAndAbsence)
            .IsUnique()
            .HasFilter("kind = 'WelcomeBack'")
            .HasDatabaseName(NotificationConstraints.OneWelcomeBackPerMemberAndAbsence);

        // Once per member and broadcast (task 10.13): a job made again after a restart, or a
        // broadcast continued, cannot write to anyone a second time.
        builder.HasIndex(notification => new { notification.BroadcastId, notification.MemberId })
            .IsUnique()
            .HasFilter("broadcast_id IS NOT NULL")
            .HasDatabaseName(NotificationConstraints.OnePerBroadcastAndMember);

        // Once a day per member and trainer (task 15.4c): further requests that day reach the
        // trainer in the app only, so changing back and forth cannot cost many SMS.
        builder.HasIndex(notification => new { notification.MemberId, notification.TrainerId, notification.ReportDate })
            .IsUnique()
            .HasFilter("kind = 'TrainerRequest'")
            .HasDatabaseName(NotificationConstraints.OneTrainerRequestPerMemberTrainerAndDay);

        // The member's two after a coaching request (task 15.7r), once a day per member and trainer
        // each, as the trainer's. Named, because the three indexes are on the same columns.
        builder.HasIndex(
                notification => new { notification.MemberId, notification.TrainerId, notification.ReportDate },
                NotificationConstraints.OneCoachingWelcomePerMemberTrainerAndDay)
            .IsUnique()
            .HasFilter("kind = 'CoachingWelcome'")
            .HasDatabaseName(NotificationConstraints.OneCoachingWelcomePerMemberTrainerAndDay);

        builder.HasIndex(
                notification => new { notification.MemberId, notification.TrainerId, notification.ReportDate },
                NotificationConstraints.OneRenewalWelcomePerMemberTrainerAndDay)
            .IsUnique()
            .HasFilter("kind = 'RenewalWelcome'")
            .HasDatabaseName(NotificationConstraints.OneRenewalWelcomePerMemberTrainerAndDay);

        // The trainer's SMS about a student's pick (task 15.6d), once a day per member and trainer,
        // as the trainer's about a request: picking again that day reaches them in the app only.
        builder.HasIndex(
                notification => new { notification.MemberId, notification.TrainerId, notification.ReportDate },
                NotificationConstraints.OneScheduleRequestPerMemberTrainerAndDay)
            .IsUnique()
            .HasFilter("kind = 'ScheduleRequest'")
            .HasDatabaseName(NotificationConstraints.OneScheduleRequestPerMemberTrainerAndDay);

        // The month's first student's SMS (task 15.7t), once per member, trainer and month: the
        // report date is the month's first day.
        builder.HasIndex(
                notification => new { notification.MemberId, notification.TrainerId, notification.ReportDate },
                NotificationConstraints.OneTopStudentPerMemberTrainerAndMonth)
            .IsUnique()
            .HasFilter("kind = 'TopStudent'")
            .HasDatabaseName(NotificationConstraints.OneTopStudentPerMemberTrainerAndMonth);

        // Once per member and trainer's save (task 15.6c): however many of their sessions it cancelled.
        builder.HasIndex(notification => new { notification.MemberId, notification.TimetableChangeId })
            .IsUnique()
            .HasFilter("kind = 'SessionCancelled'")
            .HasDatabaseName(NotificationConstraints.OneSessionCancelledPerMemberAndChange);

        // Once per link and last day (task 15.7n): a «تمدید» or a «ویرایش» that moves the last day
        // earns the new one its own, when it comes near.
        builder.HasIndex(notification => new { notification.TrainerLinkId, notification.PeriodEndsOn })
            .IsUnique()
            .HasFilter("kind = 'CoachingPeriodEnding'")
            .HasDatabaseName(NotificationConstraints.OneCoachingPeriodEndingPerLinkAndLastDay);

        // Once per charge of a wallet (task 18.3).
        builder.HasIndex(notification => notification.PaymentId)
            .IsUnique()
            .HasFilter("payment_id IS NOT NULL")
            .HasDatabaseName(NotificationConstraints.OnePerWalletCharge);

        builder.Property(notification => notification.Version).IsRowVersion();
    }
}
