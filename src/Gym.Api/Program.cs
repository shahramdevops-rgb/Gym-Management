using Gym.Api.Admin;
using Gym.Api.Admin.Demo;
using Gym.Api.Configuration;
using Gym.Api.Endpoints;
using Gym.Api.Middleware;
using Gym.Application;
using Gym.Infrastructure;
using Gym.Infrastructure.Identity;
using Gym.Infrastructure.Jobs;

using Hangfire;

using Scalar.AspNetCore;

using Serilog;

// Covers failures that happen before the host exists; replaced by the configured logger below.
SerilogConfiguration.UseBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.Host.UseConfiguredSerilog();

    // The composition root names layers, not packages. Everything a layer needs is registered
    // by that layer's own extension method.
    builder.Services.AddApplication();
    builder.Services.AddInfrastructure(builder.Configuration);

    // The error contract: one ProblemDetails shape for every failure, and a handler of last
    // resort so an escaped exception becomes that same shape instead of an empty 500.
    builder.Services.AddApiProblemDetails();
    builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

    // Since .NET 10 the exception handler middleware does not log an exception that an
    // IExceptionHandler handled, unless told to. GlobalExceptionHandler handles every one, so
    // without this a 500's exception would reach no log at all (task 11.3).
    builder.Services.Configure<ExceptionHandlerOptions>(options => options.SuppressDiagnosticsCallback = _ => false);

    builder.Services.AddJwtAuthentication();
    builder.Services.AddApiRateLimiting(builder.Configuration);
    builder.Services.AddApiForwardedHeaders(builder.Configuration);

    builder.Services.AddOpenApi();

    if (builder.Environment.IsDevelopment())
    {
        builder.Services.AddVitePolicy(builder.Configuration);
    }

    // `admin seed-demo` runs the real handlers on a clock it moves itself, as the users it chooses,
    // with the fake SMS sender. Only that command gets these (Admin/Demo/DemoServices.cs).
    if (DemoServices.IsDemoSeedCommand(args))
    {
        builder.Services.AddDemoSeedServices();
    }

    var app = builder.Build();

    // `dotnet Gym.Api.dll admin …` runs one console command against the database and exits,
    // without starting the web server, the jobs or seeding (Admin/AdminConsole.cs).
    if (AdminConsole.IsAdminCommand(args))
    {
        Environment.ExitCode = await AdminConsole.RunAsync(app.Services, args[1..], Console.In, Console.Out);
        return;
    }

    // Idempotent: does nothing once an Owner already exists, and does nothing at all if
    // Seed:OwnerUserName/OwnerPassword are not configured. See IdentitySeeder for why it
    // must never query the database on that second path — WebApplicationFactory reaches
    // this line before the integration test fixture applies migrations.
    using (var scope = app.Services.CreateScope())
    {
        await IdentitySeeder.SeedOwnerAsync(scope.ServiceProvider, app.Configuration);
    }

    // Registers the nightly auto-checkout job with Hangfire (BUSINESS_RULES.md §7). Idempotent:
    // AddOrUpdate overwrites the same job id's schedule rather than duplicating it.
    RecurringJobScheduler.ScheduleRecurringJobs(app.Services);

    // Before anything that reads the client's address (request logging, the rate limiter, the
    // audit log's IP), so they all see the real client and not the reverse proxy.
    app.UseApiForwardedHeaders();

    // Next, so the id is attached to everything that follows, including failures raised by
    // later middleware.
    app.UseMiddleware<CorrelationIdMiddleware>();

    // Before routing and before anything that reads the path: a path with an encoded slash would
    // reach the API somewhere else than the reverse proxy believed it allowed (16.4's review).
    app.UseMiddleware<EncodedSlashMiddleware>();

    // Outside the exception handler, so the line records the status the client actually got
    // (task 11.3). Inside it, the request log saw the raw exception and wrote "500" at Error even
    // for a request the browser had cancelled, which the exception handler answers with 499. A
    // real failure is still at Error: its status is 500, and the exception handler logs the
    // exception itself, with the same correlation id.
    app.UseSerilogRequestLogging(SerilogConfiguration.ConfigureRequestLogging);

    // After the correlation id, so a failed request still returns the id in its header and
    // its ProblemDetails body; before everything else, so it catches what those throw.
    app.UseExceptionHandler();

    if (app.Environment.IsDevelopment())
    {
        // Plain branch middleware (Hangfire's own request pipeline, not a routed endpoint), so
        // it has no [AllowAnonymous] to reach for the way MapOpenApi/MapScalarApiReference do
        // below. Placed before UseAuthentication/UseAuthorization so it never reaches the
        // fallback policy those set up — the same reasoning as Scalar being a development
        // convenience gated on the environment rather than a real per-Owner login, because the
        // JWT bearer scheme this API otherwise uses has no way to authenticate a plain browser
        // navigation. It stays Development-only (decided in task 11.2): in production nothing
        // maps it and Caddy proxies no path to it, so there is no login to get wrong.
        app.UseHangfireDashboard("/hangfire");
    }

    // Scalar and a permissive CORS policy are development conveniences. Gating them on the
    // environment makes "do not ship the API explorer" a property of the code rather than a
    // deployment checklist item somebody has to remember.
    //
    // CORS runs before authentication, so a browser's preflight request (which never carries a
    // token) is answered instead of being refused with 401.
    if (app.Environment.IsDevelopment())
    {
        app.UseCors(CorsConfiguration.PolicyName);
    }

    // The rate limiter runs before authentication, so a flood of requests is turned away before
    // any token is checked or any password is hashed.
    app.UseRateLimiter();
    app.UseAuthentication();
    app.UseAuthorization();

    if (app.Environment.IsDevelopment())
    {
        // Anonymous explicitly: the fallback policy (AddJwtAuthentication) would otherwise
        // require a token just to read the API documentation.
        app.MapOpenApi().AllowAnonymous();
        app.MapScalarApiReference(options => options.WithTitle("Gym Management API")).AllowAnonymous();

        // The site's sign-in code on the code screen, for trying the app without a phone.
        app.MapSiteDevelopmentCodeEndpoints();
    }

    // A pretend bank to pay at, for the developer's machine and the end-to-end tests; the method maps
    // nothing in Production, or beside the real gateway.
    app.MapFakeBankEndpoints();

    // Reports the database, not just the process: see AddDbContextCheck in AddInfrastructure.
    // Anonymous on purpose — this is what a container orchestrator and CI poll.
    app.MapHealthChecks("/health").AllowAnonymous();

    app.MapAuthEndpoints();
    app.MapSiteAuthEndpoints();
    app.MapSiteCoachingEndpoints();
    app.MapSiteRecordsEndpoints();
    app.MapSitePurchaseEndpoints();
    app.MapSiteTimetableEndpoints();
    app.MapSiteBookingEndpoints();
    app.MapStaffEndpoints();
    app.MapMembersEndpoints();
    app.MapSiteUsersEndpoints();
    app.MapShopEndpoints();
    app.MapSiteShopEndpoints();
    app.MapSitePricesEndpoints();
    app.MapSiteTrainersEndpoints();
    app.MapPricingEndpoints();
    app.MapLastEntryEndpoints();
    app.MapSubscriptionsEndpoints();
    app.MapPaymentsEndpoints();
    app.MapOnlinePaymentsEndpoints();
    app.MapWalletsEndpoints();
    app.MapLockersEndpoints();
    app.MapAttendanceEndpoints();
    app.MapServiceChargesEndpoints();
    app.MapProductCategoriesEndpoints();
    app.MapProductsEndpoints();
    app.MapCafeOrdersEndpoints();
    app.MapExpenseCategoriesEndpoints();
    app.MapDiscountCodesEndpoints();
    app.MapAnnouncementsEndpoints();
    app.MapExpensesEndpoints();
    app.MapPayablesEndpoints();
    app.MapSmsEndpoints();
    app.MapHistoryEndpoints();
    app.MapTrainersEndpoints();
    app.MapReportsEndpoints();
    app.MapAuditEndpoints();

    app.Run();
}
// Not HostAbortedException: `dotnet ef` builds the host only to read its services and then stops it
// on purpose by throwing this, so logging it as fatal made every migration command look like a crash.
catch (Exception exception) when (exception is not HostAbortedException)
{
    Log.Fatal(exception, "The API terminated unexpectedly during startup.");
    throw;
}
finally
{
    // Serilog buffers when writing to Seq over the network, so an abrupt exit would drop the
    // last events — including, typically, the ones explaining why it exited.
    Log.CloseAndFlush();
}

// Exposed so task 0.6's WebApplicationFactory<Program> has a type to name. Top-level
// statements compile to an internal Program class, which the test project cannot see.
public partial class Program;
