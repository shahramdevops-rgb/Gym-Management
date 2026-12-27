using Gym.Api.Authorization;
using Gym.Api.Common;
using Gym.Api.Filters;
using Gym.Application.Common.Paging;
using Gym.Application.Payments;
using Gym.Application.Payments.GetHandover;
using Gym.Application.Payments.ListMemberPayments;
using Gym.Application.Payments.PreviewCancel;
using Gym.Application.Payments.RegisterPayment;
using Gym.Application.Payments.SettleMemberDebt;
using Gym.Application.Payments.UndoPayment;

namespace Gym.Api.Endpoints;

/// <summary>
/// Payments (BUSINESS_RULES.md §5). Registering a payment is front-desk work, so both roles. There
/// is no refund endpoint: what was paid is given back by the cancel or void that undoes what it was for (§5,
/// roadmap 6.5.37), or the Owner says of one payment that its money never came (§18).
/// </summary>
public static class PaymentsEndpoints
{
    public static IEndpointRouteBuilder MapPaymentsEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var payments = app.MapGroup("/api/subscriptions/{subscriptionId:guid}/payments")
            .WithTags("Payments")
            .RequireAuthorization(Policies.StaffOrOwner)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        payments.MapPost("/", async (Guid subscriptionId, RegisterPaymentCommand command, RegisterPaymentHandler handler, CancellationToken ct) =>
                (await handler.Handle(subscriptionId, command, ct)).ToHttpResult(payment => Created(subscriptionId, "payments", payment)))
            .AddEndpointFilter<ValidationFilter<RegisterPaymentCommand>>()
            .WithName("RegisterPayment")
            .Produces<PaymentResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        var memberPayments = app.MapGroup("/api/members/{memberId:guid}/payments")
            .WithTags("Payments")
            .RequireAuthorization(Policies.StaffOrOwner)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        memberPayments.MapGet("/", async (Guid memberId, [AsParameters] ListMemberPaymentsQuery query, ListMemberPaymentsHandler handler, CancellationToken ct) =>
                (await handler.Handle(memberId, query, ct)).ToHttpResult())
            .AddEndpointFilter<ValidationFilter<ListMemberPaymentsQuery>>()
            .WithName("ListMemberPayments")
            .Produces<PagedResponse<PaymentHistoryResponse>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        // One amount over several owed items (BUSINESS_RULES.md §5 Settling several items at once).
        // Answered 200, not 201: it creates several payments, and there is no one resource to point at.
        var settlements = app.MapGroup("/api/members/{memberId:guid}/settlements")
            .WithTags("Payments")
            .RequireAuthorization(Policies.StaffOrOwner)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        settlements.MapPost("/", async (Guid memberId, SettleMemberDebtCommand command, SettleMemberDebtHandler handler, CancellationToken ct) =>
                (await handler.Handle(memberId, command, ct)).ToHttpResult())
            .AddEndpointFilter<ValidationFilter<SettleMemberDebtCommand>>()
            .WithName("SettleMemberDebt")
            .Produces<SettlementResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        MapNeverReceived(app);

        return app;
    }

    private static void MapNeverReceived(IEndpointRouteBuilder app)
    {
        var payments = app.MapGroup("/api/payments")
            .WithTags("Payments")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        // Read by whoever cancels, so both roles: where the money will go, before they say yes.
        payments.MapGet("/cancel-preview", async ([AsParameters] PreviewCancelQuery query, PreviewCancelHandler handler, CancellationToken ct) =>
                (await handler.Handle(query, ct)).ToHttpResult())
            .RequireAuthorization(Policies.StaffOrOwner)
            .WithName("PreviewCancel")
            .Produces<CancelPreviewResponse>();

        payments.MapGet("/{id:guid}/handover", async (Guid id, GetHandoverHandler handler, CancellationToken ct) =>
                (await handler.Handle(id, ct)).ToHttpResult())
            .RequireAuthorization(Policies.OwnerOnly)
            .WithName("GetHandover")
            .Produces<HandoverResponse>()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        payments.MapPost("/{id:guid}/undo", async (Guid id, UndoPaymentCommand command, UndoPaymentHandler handler, CancellationToken ct) =>
                (await handler.Handle(id, command, ct)).ToHttpResult())
            .RequireAuthorization(Policies.OwnerOnly)
            .AddEndpointFilter<ValidationFilter<UndoPaymentCommand>>()
            .WithName("UndoPayment")
            .Produces<HandoverResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
    }

    private static IResult Created(Guid subscriptionId, string segment, PaymentResponse payment) =>
        Results.Created($"/api/subscriptions/{subscriptionId}/{segment}/{payment.Id}", payment);
}
