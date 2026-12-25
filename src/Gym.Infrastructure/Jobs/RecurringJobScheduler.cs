using Gym.Application.Attendances.AutoCheckout;
using Gym.Application.Coaching.AnnounceTopStudents;
using Gym.Application.Common;
using Gym.Application.Notifications.CheckSmsDelivery;

using Hangfire;

using Microsoft.Extensions.DependencyInjection;

namespace Gym.Infrastructure.Jobs;

/// <summary>
/// Schedules the recurring jobs. Called once from <c>Program.cs</c> after the host is built, the
/// same place <c>IdentitySeeder.SeedOwnerAsync</c> runs, because both need a built
/// <see cref="IServiceProvider"/> to resolve scoped configuration.
/// </summary>
public static class RecurringJobScheduler
{
    public const string AutoCheckoutJobId = "attendance-auto-checkout";

    public const string SmsDeliveryCheckJobId = "notifications-delivery-check";

    public const string SmsCancelledResendJobId = "notifications-cancelled-resend";

    public const string TopStudentsJobId = "coaching-top-students";

    public const string OnlinePaymentsJobId = "online-payments-settle";

    public const string OlderOnlinePaymentsJobId = "online-payments-settle-older";

    /// <summary>
    /// How often the last hour's online payments nobody came back from are settled (BUSINESS_RULES.md
    /// §17). The gateway gives money that is not verified in time back to the member; its guide does
    /// not say how long that is, only an old post of theirs: about 15 minutes.
    /// </summary>
    public const string OnlinePaymentsCron = "*/2 * * * *";

    /// <summary>
    /// The same for the older ones: about every 15 minutes, in odd minutes, which the job above never
    /// starts in, so a hanging gateway does not hold both of the app's workers from the same moment.
    /// </summary>
    public const string OlderOnlinePaymentsCron = "7,23,37,53 * * * *";

    /// <summary>
    /// When the nightly run tells the month's top students (BUSINESS_RULES.md §15 <i>The month's top
    /// students</i>, task 15.7t), in <c>Gym:TimeZone</c>: after midnight, so the first night of a
    /// month tells the month before; it does nothing on the other nights.
    /// </summary>
    public static readonly TimeOnly TopStudentsTime = new(0, 30);

    /// <summary>
    /// How often the provider is asked about today's messages, and what it cancelled is sent again
    /// (BUSINESS_RULES.md §10 <i>Sending</i>, task 10.16): each one waits 30 minutes between tries.
    /// </summary>
    public const string SmsCancelledResendCron = "*/15 * * * *";

    /// <summary>
    /// When the nightly delivery check runs, in <c>Gym:TimeZone</c> (BUSINESS_RULES.md §10 <i>Sending</i>):
    /// after the last send of the day (22:00), and every 24 hours, inside the provider's 48.
    /// </summary>
    public static readonly TimeOnly SmsDeliveryCheckTime = new(23, 30);

    public static void ScheduleRecurringJobs(IServiceProvider services)
    {
        ArgumentNullException.ThrowIfNull(services);

        using var scope = services.CreateScope();
        var recurringJobs = scope.ServiceProvider.GetRequiredService<IRecurringJobManager>();
        var attendancePolicy = scope.ServiceProvider.GetRequiredService<IAttendancePolicy>();
        var calendar = scope.ServiceProvider.GetRequiredService<IGymCalendar>();

        // Gym:ClosingTime as a cron "minute hour * * *", scheduled in Gym:TimeZone so it fires
        // at that local time regardless of the server's own clock or DST (BUSINESS_RULES.md §0, §7).
        var closingTime = attendancePolicy.ClosingTime;
        var cronExpression = $"{closingTime.Minute} {closingTime.Hour} * * *";

        recurringJobs.AddOrUpdate<AutoCheckoutHandler>(
            AutoCheckoutJobId,
            handler => handler.Handle(CancellationToken.None),
            cronExpression,
            new RecurringJobOptions { TimeZone = calendar.TimeZone });

        // Every night, whatever the SMS settings: with nothing sent in the last 48 hours it asks nothing.
        recurringJobs.AddOrUpdate<CheckSmsDeliveryHandler>(
            SmsDeliveryCheckJobId,
            handler => handler.Handle(CancellationToken.None),
            $"{SmsDeliveryCheckTime.Minute} {SmsDeliveryCheckTime.Hour} * * *",
            new RecurringJobOptions { TimeZone = calendar.TimeZone });

        // All day, whatever the settings: the handler sends nothing outside the hours or with SMS off,
        // and with nothing sent today it asks the provider nothing.
        recurringJobs.AddOrUpdate<CancelledSmsResendJob>(
            SmsCancelledResendJobId,
            job => job.Run(CancellationToken.None),
            SmsCancelledResendCron,
            new RecurringJobOptions { TimeZone = calendar.TimeZone });

        // Every night: only the first nights of a month find a month to tell, and each month is told once.
        recurringJobs.AddOrUpdate<AnnounceTopStudentsHandler>(
            TopStudentsJobId,
            handler => handler.Handle(CancellationToken.None),
            $"{TopStudentsTime.Minute} {TopStudentsTime.Hour} * * *",
            new RecurringJobOptions { TimeZone = calendar.TimeZone });

        // All day, buying open or not: with nothing waiting it is one small query.
        recurringJobs.AddOrUpdate<OnlinePaymentsJob>(
            OnlinePaymentsJobId,
            job => job.RunNew(CancellationToken.None),
            OnlinePaymentsCron,
            new RecurringJobOptions { TimeZone = calendar.TimeZone });

        recurringJobs.AddOrUpdate<OnlinePaymentsJob>(
            OlderOnlinePaymentsJobId,
            job => job.RunOlder(CancellationToken.None),
            OlderOnlinePaymentsCron,
            new RecurringJobOptions { TimeZone = calendar.TimeZone });
    }
}
