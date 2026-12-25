using Gym.Application.Accounts;
using Gym.Application.Common;
using Gym.Application.Common.Files;
using Gym.Application.Common.Security;
using Gym.Application.Common.Sms;
using Gym.Application.Staff;
using Gym.Domain.Auth;
using Gym.Domain.Notifications;
using Gym.Infrastructure.Attendances;
using Gym.Infrastructure.Calendar;
using Gym.Infrastructure.Files;
using Gym.Infrastructure.Identity;
using Gym.Infrastructure.Jobs;
using Gym.Infrastructure.OnlinePayments;
using Gym.Infrastructure.Persistence;
using Gym.Infrastructure.Phones;
using Gym.Infrastructure.SiteAuth;
using Gym.Infrastructure.Sms;
using Gym.Infrastructure.Persistence.Interceptors;
using Gym.Infrastructure.Subscriptions;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

using Npgsql;

namespace Gym.Infrastructure;

/// <summary>
/// The one entry point Gym.Api uses to wire up this layer. Keeping the registrations here
/// rather than in <c>Program.cs</c> means the composition root names a layer, not a provider.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        var connectionString = BuildConnectionString(configuration);

        // TryAdd, because task 0.4 registers TimeProvider in Program.cs as well. The rule in
        // CLAUDE.md is that nothing calls DateTime.UtcNow, so the clock has to be injectable
        // and the tests can substitute FakeTimeProvider.
        services.TryAddSingleton(TimeProvider.System);

        // Stateless and depend only on singletons (ICurrentUser reads the current request
        // through an accessor), so one instance of each serves every context.
        services.AddSingleton<AuditableEntityInterceptor>();
        services.AddSingleton<AuditLogInterceptor>();

        services.AddDbContext<AppDbContext>((provider, options) => options
            .UseNpgsql(connectionString)
            // PascalCase CLR names to snake_case database names, so C# reads like C# and SQL
            // reads like SQL. It also removes the need to quote identifiers by hand in
            // Postgres, which folds unquoted names to lower case.
            .UseSnakeCaseNamingConvention()
            // Order matters: timestamps are stamped first, then the audit log reads the entries.
            .AddInterceptors(
                provider.GetRequiredService<AuditableEntityInterceptor>(),
                provider.GetRequiredService<AuditLogInterceptor>()));

        // Application asks for the interface; it resolves to the same scoped instance the
        // framework already tracks, so both views share one change tracker and one transaction.
        services.AddScoped<IAppDbContext>(provider => provider.GetRequiredService<AppDbContext>());

        // AddIdentityCore, not AddIdentity: AddIdentity also registers cookie authentication and
        // SignInManager. This API authenticates with JWT bearer tokens, and UserAuthenticator
        // does its password and lockout checks with UserManager alone.
        services.AddIdentityCore<User>(options =>
            {
                // BUSINESS_RULES.md §1: 5 consecutive wrong passwords lock the account for
                // 15 minutes. AllowedForNewUsers sets LockoutEnabled on every account created
                // from now on, the Owner included.
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                options.Lockout.AllowedForNewUsers = true;

                // BUSINESS_RULES.md §1 and PasswordPolicy: length and a blocklist, no composition
                // rules. Identity's per-class checks are switched off; PasswordPolicyValidator
                // applies the whole policy. RequiredLength stays as Identity's own backstop.
                options.User.AllowedUserNameCharacters = UserNamePolicy.AllowedCharacters;
                options.Password.RequiredLength = PasswordPolicy.MinimumLength;
                options.Password.RequireDigit = false;
                options.Password.RequireLowercase = false;
                options.Password.RequireUppercase = false;
                options.Password.RequireNonAlphanumeric = false;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddPasswordValidator<PasswordPolicyValidator>();

        services.AddScoped<IUserAuthenticator, UserAuthenticator>();
        services.AddScoped<IStaffAccounts, StaffAccounts>();
        services.AddScoped<IUserAccounts, UserAccounts>();
        services.AddScoped<IUserNames, UserNames>();

        // "Today" in the gym's time zone. A misspelled time zone stops the app at startup instead
        // of silently producing the wrong day.
        services.AddOptions<GymCalendarOptions>()
            .Bind(configuration.GetSection(GymCalendarOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<GymCalendarOptions>, GymCalendarOptionsValidator>();
        services.AddSingleton<IGymCalendar, GymCalendar>();

        // Gym:MaxFreezeDaysPerSubscription (BUSINESS_RULES.md §4 Freeze). Same section as the
        // calendar's time zone, a separate Options type because it is a different concern.
        services.AddOptions<SubscriptionPolicyOptions>()
            .Bind(configuration.GetSection(SubscriptionPolicyOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<SubscriptionPolicyOptions>, SubscriptionPolicyOptionsValidator>();
        services.AddSingleton<ISubscriptionPolicy, SubscriptionPolicy>();

        // Gym:CancelCheckInWindowMinutes (BUSINESS_RULES.md §7 Cancel check-in). Same section,
        // its own Options type for the same reason as the subscription policy above.
        services.AddOptions<AttendancePolicyOptions>()
            .Bind(configuration.GetSection(AttendancePolicyOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<AttendancePolicyOptions>, AttendancePolicyOptionsValidator>();
        services.AddSingleton<IAttendancePolicy, AttendancePolicy>();

        // Stateless: libphonenumber's metadata is loaded once and shared.
        services.AddOptions<PhoneOptions>().Bind(configuration.GetSection(PhoneOptions.SectionName));
        services.AddSingleton<IPhoneNormalizer, LibPhoneNumberNormalizer>();

        // Uploaded photos (16.3, ADR 0010): files on disk under Files:Root, re-encoded by SkiaSharp.
        // A missing root stops the app at startup instead of failing the first upload.
        services.AddOptions<FileStoreOptions>()
            .Bind(configuration.GetSection(FileStoreOptions.SectionName))
            .PostConfigure<IHostEnvironment>((files, environment) =>
                files.Root = string.IsNullOrWhiteSpace(files.Root) ? files.Root : Path.Combine(environment.ContentRootPath, files.Root))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<FileStoreOptions>, FileStoreOptionsValidator>();
        services.AddSingleton<IFileStore, DiskFileStore>();
        services.AddSingleton<IImageProcessor, SkiaImageProcessor>();

        // Bound from the section passed in rather than with BindConfiguration, which needs
        // IConfiguration in the container. The section is a live view, so values added to the
        // configuration later (user-secrets, a test host's settings) are still picked up.
        // ValidateOnStart turns a missing signing key into a startup failure, not a failed login.
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<JwtOptions>, JwtOptionsValidator>();
        services.AddSingleton<IAccessTokenIssuer, JwtAccessTokenIssuer>();

        // The site's sign-in (BUSINESS_RULES.md §15, ADR 0010): its own secrets, apart from the
        // staff's. A missing secret, or a key shared with the staff's, stops startup.
        services.AddOptions<SiteAuthOptions>()
            .Bind(configuration.GetSection(SiteAuthOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<SiteAuthOptions>, SiteAuthOptionsValidator>();
        services.AddSingleton<ISignInCodes, HmacSignInCodes>();
        services.AddSingleton<ISiteTokens, JwtSiteTokens>();

        // Sms:Provider chooses the sender and the account (BUSINESS_RULES.md §10): see SmsRegistration.
        // The daily runs are Hangfire recurring jobs, moved whenever the settings page is saved (task 10.3).
        services.AddSms(configuration);
        services.AddSingleton<ISmsRunSchedule, HangfireSmsRunSchedule>();
        services.AddScoped<DailySmsJob>();

        // OnlinePayments:Provider chooses the bank's gateway (BUSINESS_RULES.md §17): see OnlinePaymentRegistration.
        services.AddOnlinePayments(configuration);

        // The receipt is a background job per payment, enqueued after the payment is saved (task 10.9).
        services.AddSingleton<ISubscriptionReceiptScheduler, HangfireSubscriptionReceiptScheduler>();
        services.AddScoped<SubscriptionReceiptJob>();

        // The welcome likewise, one job per first plan, enqueued after the sale is saved (task 10.10).
        services.AddSingleton<IWelcomeScheduler, HangfireWelcomeScheduler>();
        services.AddScoped<WelcomeJob>();

        // The welcome back, one job per first visit after an absence SMS, half an hour later (task 10.20).
        services.AddSingleton<IWelcomeBackScheduler, HangfireWelcomeBackScheduler>();
        services.AddScoped<WelcomeBackJob>();

        // The trainer's SMS, one job per request on the site, enqueued after it is saved (task 15.4c).
        services.AddSingleton<ITrainerRequestSmsScheduler, HangfireTrainerRequestSmsScheduler>();
        services.AddScoped<TrainerRequestSmsJob>();

        // The cancelled session's SMS, one job per student and trainer's save (task 15.6c).
        services.AddSingleton<ISessionCancelledSmsScheduler, HangfireSessionCancelledSmsScheduler>();
        services.AddScoped<SessionCancelledSmsJob>();

        // The member's SMS after a coaching request, one job per request on the site (task 15.7r).
        services.AddSingleton<ICoachingWelcomeSmsScheduler, HangfireCoachingWelcomeSmsScheduler>();
        services.AddScoped<CoachingWelcomeSmsJob>();

        // The trainer's SMS about a student's picked program, one job per pick on the site (task 15.6d).
        services.AddSingleton<IScheduleRequestSmsScheduler, HangfireScheduleRequestSmsScheduler>();
        services.AddScoped<ScheduleRequestSmsJob>();
        services.AddSingleton<ITopStudentSmsScheduler, HangfireTopStudentSmsScheduler>();
        services.AddScoped<TopStudentSmsJob>();

        // The member's SMS about a charge of their wallet, one job per charge at the desk (task 18.3).
        services.AddSingleton<IWalletChargeSmsScheduler, HangfireWalletChargeSmsScheduler>();
        services.AddScoped<WalletChargeSmsJob>();

        // A broadcast is one job, enqueued after it is saved, which writes and sends its messages (task 10.13).
        services.AddSingleton<IBroadcastScheduler, HangfireBroadcastScheduler>();
        services.AddScoped<BroadcastJob>();

        // What the provider cancelled is sent again by itself, checked every 15 minutes (task 10.16).
        services.AddScoped<CancelledSmsResendJob>();
        services.AddScoped<OnlinePaymentsJob>();

        // One left «در حال ارسال» by a stopped server is handed to its job again at start.
        services.AddHostedService<BroadcastRecoveryService>();

        // Without this, /health would only report that the process is running, and an
        // orchestrator would happily route traffic to an API that cannot reach its database.
        services.AddHealthChecks()
            .AddDbContextCheck<AppDbContext>("database")
            .AddCheck<PendingMigrationsHealthCheck>(PendingMigrationsHealthCheck.Name);

        // The nightly auto-checkout job (BUSINESS_RULES.md §7). Scheduled once the host is
        // built, by Gym.Api.Program calling RecurringJobScheduler.ScheduleRecurringJobs.
        services.AddHangfireJobs(connectionString);

        return services;
    }

    /// <summary>
    /// Recombines the committed half of the connection string with the secret half. The
    /// password is a separate configuration key because a configuration value cannot have
    /// child keys, so it cannot be layered onto <c>ConnectionStrings:Postgres</c> directly.
    /// Locally it comes from user-secrets, in production from an environment variable.
    /// </summary>
    private static string BuildConnectionString(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Postgres")
            ?? throw new InvalidOperationException(
                "ConnectionStrings:Postgres is not configured.");

        var builder = new NpgsqlConnectionStringBuilder(connectionString);

        var password = configuration["Postgres:Password"];
        if (!string.IsNullOrWhiteSpace(password))
        {
            builder.Password = password;
        }

        // Fail at startup with an actionable message rather than at the first query with a
        // bare authentication error, the same reasoning as ${VAR:?...} in docker-compose.yml.
        if (string.IsNullOrWhiteSpace(builder.Password))
        {
            throw new InvalidOperationException(
                "No database password was configured. Locally, run: dotnet user-secrets set " +
                "\"Postgres:Password\" \"<password from .env>\" --project src/Gym.Api. " +
                "In production, supply Postgres__Password or a full ConnectionStrings__Postgres.");
        }

        builder.Options = string.IsNullOrWhiteSpace(builder.Options) ? JitOff : $"{builder.Options} {JitOff}";

        // Npgsql first tries Kerberos (GSS) encryption, which this Postgres does not offer. The
        // Linux images have no Kerberos library, so every start of the API and every migration
        // logged "Cannot load library libgssapi_krb5.so.2", which reads like a fault and is not
        // one (task 11.3, production logs).
        builder.GssEncryptionMode = GssEncryptionMode.Disable;

        return builder.ConnectionString;
    }

    /// <summary>
    /// Turns Postgres's JIT compiler off for this application's sessions (task 11.3,
    /// docs/performance-review.md).
    /// </summary>
    /// <remarks>
    /// JIT compiles a query to machine code when the planner's cost estimate is high. That pays
    /// off for analytical queries that run for seconds; this app's queries run for milliseconds.
    /// The debt queries' correlated sub-selects have a high <i>estimated</i> cost, so with three
    /// years of data Postgres spent 410 ms compiling a query that then ran in 60 ms. Set here, on
    /// the connection, it holds the same in development, the tests and production, and needs no
    /// change to the server's Postgres.
    /// </remarks>
    private const string JitOff = "-c jit=off";
}
