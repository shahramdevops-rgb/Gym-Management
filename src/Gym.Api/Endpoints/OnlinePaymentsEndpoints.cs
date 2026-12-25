using Gym.Api.Authorization;
using Gym.Api.Common;
using Gym.Api.Filters;
using Gym.Application.OnlinePayments.RecordRefundSent;

namespace Gym.Api.Endpoints;

/// <summary>
/// The panel's side of plans bought online (BUSINESS_RULES.md §17, task 17.4). The member's side is
/// <see cref="SitePurchaseEndpoints"/>, behind the site's own sign-in.
/// </summary>
public static class OnlinePaymentsEndpoints
{
    public static IEndpointRouteBuilder MapOnlinePaymentsEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        // Owner only, as the cancel that owes the money is (§1).
        var group = app.MapGroup("/api/online-payments")
            .WithTags("OnlinePayments")
            .RequireAuthorization(Policies.OwnerOnly)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapPost("/{id:guid}/refund-sent", async (
                Guid id,
                RecordRefundSentCommand command,
                RecordRefundSentHandler handler,
                CancellationToken ct) =>
                    (await handler.Handle(id, command, ct)).ToHttpResult())
            .AddEndpointFilter<ValidationFilter<RecordRefundSentCommand>>()
            .WithName("RecordRefundSent")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        return app;
    }
}
