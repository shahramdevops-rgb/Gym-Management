using Gym.Api.Authorization;
using Gym.Api.Filters;
using Gym.Application.Reports.GetAbsenceSmsEffect;
using Gym.Application.Reports.GetAttendanceReport;
using Gym.Application.Reports.GetFinancialReport;
using Gym.Application.Reports.GetFreePlans;
using Gym.Application.Reports.GetMembersReport;
using Gym.Application.Reports.GetNeedsAttention;
using Gym.Application.Reports.GetReceivables;
using Gym.Application.Reports.GetSubscriptionsSnapshot;
using Gym.Application.Reports.GetTodaySummary;
using Gym.Application.Reports.GetTopCafeProducts;
using Gym.Application.Reports.GetWalletsHeld;

namespace Gym.Api.Endpoints;

/// <summary>
/// The figures behind the Owner's dashboard (BUSINESS_RULES.md §12 <i>Financial report</i>,
/// <i>Receivables</i>, <i>Operational reports</i>, <i>Needs attention</i>, <i>The absence SMS's
/// effect</i>, roadmap 9.1, 9.2 and 10.19), and today's summary for the Owner's phone
/// (<i>Today's summary</i>, 13.5). Owner only, reading included.
/// </summary>
public static class ReportsEndpoints
{
    public static IEndpointRouteBuilder MapReportsEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var reports = app.MapGroup("/api/reports")
            .WithTags("Reports")
            .RequireAuthorization(Policies.OwnerOnly)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        reports.MapGet("/financial", async (
                [AsParameters] GetFinancialReportQuery query,
                GetFinancialReportHandler handler,
                CancellationToken ct) =>
                    Results.Ok(await handler.Handle(query, ct)))
            .AddEndpointFilter<ValidationFilter<GetFinancialReportQuery>>()
            .WithName("GetFinancialReport")
            .Produces<FinancialReportResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        reports.MapGet("/receivables", async (
                GetReceivablesHandler handler,
                CancellationToken ct) =>
                    Results.Ok(await handler.Handle(ct)))
            .WithName("GetReceivables")
            .Produces<ReceivablesResponse>();

        // What the gym holds for its members now (§18 In the reports, roadmap 18.2).
        reports.MapGet("/wallets", async (
                GetWalletsHeldHandler handler,
                CancellationToken ct) =>
                    Results.Ok(await handler.Handle(ct)))
            .WithName("GetWalletsHeld")
            .Produces<WalletsHeldResponse>();

        reports.MapGet("/attendance", async (
                [AsParameters] GetAttendanceReportQuery query,
                GetAttendanceReportHandler handler,
                CancellationToken ct) =>
                    Results.Ok(await handler.Handle(query, ct)))
            .AddEndpointFilter<ValidationFilter<GetAttendanceReportQuery>>()
            .WithName("GetAttendanceReport")
            .Produces<AttendanceReportResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        reports.MapGet("/subscriptions", async (
                GetSubscriptionsSnapshotHandler handler,
                CancellationToken ct) =>
                    Results.Ok(await handler.Handle(ct)))
            .WithName("GetSubscriptionsSnapshot")
            .Produces<SubscriptionsSnapshotResponse>();

        reports.MapGet("/cafe-products", async (
                [AsParameters] GetTopCafeProductsQuery query,
                GetTopCafeProductsHandler handler,
                CancellationToken ct) =>
                    Results.Ok(await handler.Handle(query, ct)))
            .AddEndpointFilter<ValidationFilter<GetTopCafeProductsQuery>>()
            .WithName("GetTopCafeProducts")
            .Produces<IReadOnlyList<TopCafeProductResponse>>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        reports.MapGet("/needs-attention", async (
                GetNeedsAttentionHandler handler,
                CancellationToken ct) =>
                    Results.Ok(await handler.Handle(ct)))
            .WithName("GetNeedsAttention")
            .Produces<NeedsAttentionResponse>();

        reports.MapGet("/members", async (
                [AsParameters] GetMembersReportQuery query,
                GetMembersReportHandler handler,
                CancellationToken ct) =>
                    Results.Ok(await handler.Handle(query, ct)))
            .AddEndpointFilter<ValidationFilter<GetMembersReportQuery>>()
            .WithName("GetMembersReport")
            .Produces<MembersReportResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        // The free plans given in the range (§12 Free plans, task 6.5.39): left out of every figure
        // above, so listed on their own.
        reports.MapGet("/free-plans", async (
                [AsParameters] GetFreePlansQuery query,
                GetFreePlansHandler handler,
                CancellationToken ct) =>
                    Results.Ok(await handler.Handle(query, ct)))
            .AddEndpointFilter<ValidationFilter<GetFreePlansQuery>>()
            .WithName("GetFreePlans")
            .Produces<FreePlansResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        reports.MapGet("/absence-sms", async (
                GetAbsenceSmsEffectHandler handler,
                CancellationToken ct) =>
                    Results.Ok(await handler.Handle(ct)))
            .WithName("GetAbsenceSmsEffect")
            .Produces<AbsenceSmsEffectResponse>();

        reports.MapGet("/today", async (
                GetTodaySummaryHandler handler,
                CancellationToken ct) =>
                    Results.Ok(await handler.Handle(ct)))
            .WithName("GetTodaySummary")
            .Produces<TodaySummaryResponse>();

        return app;
    }
}
