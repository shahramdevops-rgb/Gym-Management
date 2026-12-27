using Gym.Application.Common.Sms;
using Gym.Infrastructure.Jobs;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Gym.Api.IntegrationTests.Infrastructure;

/// <summary>
/// Boots the real <c>Program.cs</c> in process, pointed at a throwaway database.
/// </summary>
/// <remarks>
/// <para>
/// The connection string is handed over as an <i>environment variable</i>, not through
/// <c>ConfigureAppConfiguration</c>. With minimal hosting, <c>Program.cs</c> calls
/// <c>AddInfrastructure(builder.Configuration)</c> before <c>builder.Build()</c>, so the
/// registrations have already read configuration by the time a factory's configuration delta
/// is applied — the override arrives too late and the app starts with no connection string at
/// all. The environment is already in place when <c>CreateBuilder</c> runs, and it is exactly
/// how production supplies this value (see <c>AddInfrastructure</c>'s error message), so the
/// test travels the real path instead of a test-only hook.
/// </para>
/// <para>
/// The environment is <c>Testing</c>, not <c>Development</c>: the Scalar UI and the permissive
/// CORS policy are development-only conveniences, and a suite that ran with them switched on
/// would not be exercising the pipeline that gets deployed.
/// </para>
/// <para>
/// Both variables are process-wide, which is safe here because one fixture owns one factory
/// for the whole run; they are cleared again on disposal.
/// </para>
/// </remarks>
internal sealed class GymApiFactory : WebApplicationFactory<Program>
{
    private const string ConnectionStringVariable = "ConnectionStrings__Postgres";
    private const string EnvironmentVariable = "ASPNETCORE_ENVIRONMENT";
    private const string TestingEnvironment = "Testing";

    // A test-only key: it signs tokens for a throwaway database and is worthless anywhere else.
    private const string SigningKeyVariable = "Jwt__SigningKey";
    private const string TestSigningKey = "integration-tests-signing-key-0123456789abcdef";

    // The same for the site's one-time codes (BUSINESS_RULES.md §15).
    private const string CodeSecretVariable = "SiteAuth__CodeSecret";
    private const string TestCodeSecret = "integration-tests-site-code-secret-0123456789";

    // And for the site's tokens: a key of its own, as the API insists (SiteAuthOptionsValidator).
    private const string SiteSigningKeyVariable = "SiteAuth__SigningKey";
    private const string TestSiteSigningKey = "integration-tests-site-signing-key-0123456789";

    // The real limit is 10 logins per minute per IP, and every test client shares one address,
    // so the suite would trip it within seconds. The test that proves the limiter works builds
    // its own host with a low limit (see LoginRateLimitTests).
    private const string LoginPermitLimitVariable = "RateLimiting__Login__PermitLimit";
    private const string TestLoginPermitLimit = "100000";

    // The same for refresh and logout (60 a minute per IP): see SessionRateLimitTests.
    private const string SessionPermitLimitVariable = "RateLimiting__Session__PermitLimit";
    private const string TestSessionPermitLimit = "100000";

    // The same for the site's code requests (20 per 10 minutes per IP): see SiteCodeRateLimitTests.
    private const string SiteCodePermitLimitVariable = "RateLimiting__SiteCode__PermitLimit";
    private const string TestSiteCodePermitLimit = "100000";

    // The site's sign-ins (30 per 10 minutes) and sessions (60 a minute) the same way.
    private const string SiteSignInPermitLimitVariable = "RateLimiting__SiteSignIn__PermitLimit";
    private const string SiteSessionPermitLimitVariable = "RateLimiting__SiteSession__PermitLimit";
    private const string TestSitePermitLimit = "100000";

    // Tests always use the fake sender (BUSINESS_RULES.md §10), whatever a developer has set for
    // their own machine: a test run must never reach the SMS provider or spend its credit.
    private const string SmsProviderVariable = "Sms__Provider";
    private const string TestSmsProvider = "Fake";

    // Buying online is open here, with no bank behind it (BUSINESS_RULES.md §17), and its limits (30
    // purchases per 10 minutes, 60 returns a minute, per IP) are out of the way.
    private const string OnlinePaymentsEnabledVariable = "OnlinePayments__Enabled";
    private const string OnlinePaymentsProviderVariable = "OnlinePayments__Provider";
    private const string OnlinePaymentsReturnUrlVariable = "OnlinePayments__ReturnUrl";
    private const string OnlinePaymentsResultUrlVariable = "OnlinePayments__ResultUrl";
    private const string SitePurchasePermitLimitVariable = "RateLimiting__SitePurchase__PermitLimit";
    private const string SitePaymentReturnPermitLimitVariable = "RateLimiting__SitePaymentReturn__PermitLimit";

    /// <summary>Where the return from the bank sends the browser.</summary>
    public const string PurchaseResultUrl = "https://app.test/purchases";

    // Uploaded photos go to a folder of this run's own, removed on disposal (16.3).
    private const string FilesRootVariable = "Files__Root";

    /// <summary>Where this host keeps uploaded files; a test may look inside.</summary>
    public string FilesRoot { get; } = Path.Combine(Path.GetTempPath(), $"gym-tests-files-{Guid.NewGuid():N}");

    public GymApiFactory(string connectionString)
    {
        // The Testcontainers string already carries the password, so the separate
        // Postgres:Password key that AddInfrastructure looks for stays unset.
        Environment.SetEnvironmentVariable(ConnectionStringVariable, connectionString);
        Environment.SetEnvironmentVariable(EnvironmentVariable, TestingEnvironment);
        Environment.SetEnvironmentVariable(SigningKeyVariable, TestSigningKey);
        Environment.SetEnvironmentVariable(CodeSecretVariable, TestCodeSecret);
        Environment.SetEnvironmentVariable(SiteSigningKeyVariable, TestSiteSigningKey);
        Environment.SetEnvironmentVariable(LoginPermitLimitVariable, TestLoginPermitLimit);
        Environment.SetEnvironmentVariable(SessionPermitLimitVariable, TestSessionPermitLimit);
        Environment.SetEnvironmentVariable(SiteCodePermitLimitVariable, TestSiteCodePermitLimit);
        Environment.SetEnvironmentVariable(SiteSignInPermitLimitVariable, TestSitePermitLimit);
        Environment.SetEnvironmentVariable(SiteSessionPermitLimitVariable, TestSitePermitLimit);
        Environment.SetEnvironmentVariable(SmsProviderVariable, TestSmsProvider);
        Environment.SetEnvironmentVariable(OnlinePaymentsEnabledVariable, "true");
        Environment.SetEnvironmentVariable(OnlinePaymentsProviderVariable, "Fake");
        Environment.SetEnvironmentVariable(OnlinePaymentsReturnUrlVariable, "https://gym.test/pay/return");
        Environment.SetEnvironmentVariable(OnlinePaymentsResultUrlVariable, PurchaseResultUrl);
        Environment.SetEnvironmentVariable(SitePurchasePermitLimitVariable, TestSitePermitLimit);
        Environment.SetEnvironmentVariable(SitePaymentReturnPermitLimitVariable, TestSitePermitLimit);
        Environment.SetEnvironmentVariable(FilesRootVariable, FilesRoot);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.UseEnvironment(TestingEnvironment);

        // No real SMS run, receipt, welcome, welcome back, trainer's SMS (a request or a student's pick), cancelled session's SMS, member's SMS after a coaching request or broadcast is ever scheduled from a test: see RecordingSmsRunSchedule
        // and RecordingSmsJobSchedulers.
        builder.ConfigureTestServices(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<ISmsRunSchedule, RecordingSmsRunSchedule>());
            services.Replace(ServiceDescriptor.Singleton<ISubscriptionReceiptScheduler, RecordingSubscriptionReceiptScheduler>());
            services.Replace(ServiceDescriptor.Singleton<IWelcomeScheduler, RecordingWelcomeScheduler>());
            services.Replace(ServiceDescriptor.Singleton<IWelcomeBackScheduler, RecordingWelcomeBackScheduler>());
            services.Replace(ServiceDescriptor.Singleton<ITrainerRequestSmsScheduler, RecordingTrainerRequestSmsScheduler>());
            services.Replace(ServiceDescriptor.Singleton<ISessionCancelledSmsScheduler, RecordingSessionCancelledSmsScheduler>());
            services.Replace(ServiceDescriptor.Singleton<ICoachingWelcomeSmsScheduler, RecordingCoachingWelcomeSmsScheduler>());
            services.Replace(ServiceDescriptor.Singleton<IScheduleRequestSmsScheduler, RecordingScheduleRequestSmsScheduler>());
            services.Replace(ServiceDescriptor.Singleton<ITopStudentSmsScheduler, RecordingTopStudentSmsScheduler>());
            services.Replace(ServiceDescriptor.Singleton<IWalletChargeSmsScheduler, RecordingWalletChargeSmsScheduler>());
            services.Replace(ServiceDescriptor.Singleton<IBroadcastScheduler, RecordingBroadcastScheduler>());

            // It reads the database at start, and this host starts before the test database is
            // migrated; BroadcastTests calls its handler directly.
            services.Remove(services.Single(service => service.ImplementationType == typeof(BroadcastRecoveryService)));
        });
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();

        Environment.SetEnvironmentVariable(ConnectionStringVariable, null);
        Environment.SetEnvironmentVariable(EnvironmentVariable, null);
        Environment.SetEnvironmentVariable(SigningKeyVariable, null);
        Environment.SetEnvironmentVariable(CodeSecretVariable, null);
        Environment.SetEnvironmentVariable(SiteSigningKeyVariable, null);
        Environment.SetEnvironmentVariable(LoginPermitLimitVariable, null);
        Environment.SetEnvironmentVariable(SessionPermitLimitVariable, null);
        Environment.SetEnvironmentVariable(SiteCodePermitLimitVariable, null);
        Environment.SetEnvironmentVariable(SiteSignInPermitLimitVariable, null);
        Environment.SetEnvironmentVariable(SiteSessionPermitLimitVariable, null);
        Environment.SetEnvironmentVariable(SmsProviderVariable, null);
        Environment.SetEnvironmentVariable(OnlinePaymentsEnabledVariable, null);
        Environment.SetEnvironmentVariable(OnlinePaymentsProviderVariable, null);
        Environment.SetEnvironmentVariable(OnlinePaymentsReturnUrlVariable, null);
        Environment.SetEnvironmentVariable(OnlinePaymentsResultUrlVariable, null);
        Environment.SetEnvironmentVariable(SitePurchasePermitLimitVariable, null);
        Environment.SetEnvironmentVariable(SitePaymentReturnPermitLimitVariable, null);
        Environment.SetEnvironmentVariable(FilesRootVariable, null);

        if (Directory.Exists(FilesRoot))
        {
            Directory.Delete(FilesRoot, recursive: true);
        }
    }
}
