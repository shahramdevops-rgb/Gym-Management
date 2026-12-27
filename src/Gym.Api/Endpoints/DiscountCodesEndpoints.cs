using System.Security.Claims;

using Gym.Api.Authorization;
using Gym.Api.Common;
using Gym.Api.Configuration;
using Gym.Api.Filters;
using Gym.Application.Common.Paging;
using Gym.Application.Discounts;
using Gym.Application.Discounts.CreateDiscountCode;
using Gym.Application.Discounts.ListDiscountCodes;
using Gym.Application.Discounts.PreviewDiscount;
using Gym.Application.Discounts.SetDiscountCodeStopped;

namespace Gym.Api.Endpoints;

/// <summary>
/// Discount codes (BUSINESS_RULES.md §3 <i>Discount codes</i>): the Owner makes and stops them, the desk
/// asks what one takes off for the member in front of it, and a member asks it for themselves in the app.
/// </summary>
/// <remarks>Each endpoint names its own policy, as the prices' do: three different people ask here.</remarks>
public static class DiscountCodesEndpoints
{
    private const string Prefix = "/api/discount-codes";

    public static IEndpointRouteBuilder MapDiscountCodesEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var codes = app.MapGroup(Prefix)
            .WithTags("Discount codes")
            .RequireAuthorization(Policies.OwnerOnly)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        codes.MapGet("/", async ([AsParameters] ListDiscountCodesQuery query, ListDiscountCodesHandler handler, CancellationToken ct) =>
                Results.Ok(await handler.Handle(query, ct)))
            .AddEndpointFilter<ValidationFilter<ListDiscountCodesQuery>>()
            .WithName("ListDiscountCodes")
            .Produces<PagedResponse<DiscountCodeResponse>>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        codes.MapPost("/", async (CreateDiscountCodeCommand command, CreateDiscountCodeHandler handler, CancellationToken ct) =>
                (await handler.Handle(command, ct)).ToHttpResult(code => Results.Created($"{Prefix}/{code.Id}", code)))
            .AddEndpointFilter<ValidationFilter<CreateDiscountCodeCommand>>()
            .WithName("CreateDiscountCode")
            .Produces<DiscountCodeResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        codes.MapPost("/{id:guid}/stop", async (Guid id, SetDiscountCodeStoppedHandler handler, CancellationToken ct) =>
                (await handler.Handle(id, stopped: true, ct)).ToHttpResult())
            .WithName("StopDiscountCode")
            .Produces<DiscountCodeResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        codes.MapPost("/{id:guid}/resume", async (Guid id, SetDiscountCodeStoppedHandler handler, CancellationToken ct) =>
                (await handler.Handle(id, stopped: false, ct)).ToHttpResult())
            .WithName("ResumeDiscountCode")
            .Produces<DiscountCodeResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        app.MapGet("/api/members/{memberId:guid}/discounted-price", async (
                Guid memberId, [AsParameters] PreviewDiscountQuery query, PreviewDiscountHandler handler, CancellationToken ct) =>
                    (await handler.ForMemberAsync(memberId, query, ct)).ToHttpResult())
            .RequireAuthorization(Policies.StaffOrOwner)
            .WithTags("Discount codes")
            .WithName("GetDiscountedPrice")
            .Produces<DiscountedPriceResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        // Limited per address like starting a purchase, so nobody tries codes until one fits.
        app.MapGet($"{SitePaths.Root}/me/purchases/discounted-price", async (
                ClaimsPrincipal user, [AsParameters] PreviewDiscountQuery query, PreviewDiscountHandler handler, CancellationToken ct) =>
                    (await handler.ForSiteAccountAsync(SiteUser.AccountId(user), query, ct)).ToHttpResult())
            .RequireAuthorization(Policies.SiteMember)
            .RequireRateLimiting(RateLimitingConfiguration.SiteDiscountPolicy)
            .WithTags("Discount codes")
            .WithName("GetMyDiscountedPrice")
            .Produces<DiscountedPriceResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        return app;
    }
}
