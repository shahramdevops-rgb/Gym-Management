using System.Security.Claims;

using Gym.Api.Authorization;
using Gym.Api.Common;
using Gym.Api.Configuration;
using Gym.Api.Filters;
using Gym.Application.OnlinePayments.BuyPlanFromWallet;
using Gym.Application.OnlinePayments.GetMyPurchase;
using Gym.Application.OnlinePayments.GetPlanOffer;
using Gym.Application.OnlinePayments.PayDebtFromWallet;
using Gym.Application.OnlinePayments.ReturnFromGateway;
using Gym.Application.OnlinePayments.StartDebtPayment;
using Gym.Application.OnlinePayments.StartPlanPurchase;
using Gym.Application.OnlinePayments.StartWalletCharge;
using Gym.Domain.Payments;
using Gym.Infrastructure.OnlinePayments;

using Microsoft.Extensions.Options;

namespace Gym.Api.Endpoints;

/// <summary>
/// A member buys their own plan, or pays what they owe, in the app: online (BUSINESS_RULES.md §17, ADR
/// 0012), or from their wallet (§18), which they may charge here too. Starting a purchase and asking about it are the
/// signed-in member's; the return from the bank is anyone's, because the browser arrives there on
/// another domain, with no token.
/// </summary>
public static class SitePurchaseEndpoints
{
    /// <summary>Where the bank sends the member's browser, through the gym's public domain.</summary>
    public const string ReturnPath = $"{SitePaths.Root}/payments/return";

    /// <summary>What the bank adds to the return address when the member did not pay.</summary>
    private const string NotPaidStatus = "NOK";

    /// <summary>Added to the purchase's page for such a return: it changes that page's words, nothing else.</summary>
    public const string CancelledQuery = "cancelled=1";

    /// <summary>
    /// The same for a charge of the wallet (§18): a browser nobody is signed in to cannot ask what was
    /// paid for, and must not speak of a plan.
    /// </summary>
    public const string ChargeQuery = "charge=1";

    /// <summary>The same for a debt paid online (§17 <i>Paying a debt</i>).</summary>
    public const string DebtQuery = "debt=1";

    public static IEndpointRouteBuilder MapSitePurchaseEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var purchases = app.MapGroup($"{SitePaths.Root}/me/purchases")
            .WithTags("Site purchases")
            .RequireAuthorization(Policies.SiteMember)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        purchases.MapGet("/offer", async (ClaimsPrincipal user, GetPlanOfferHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), ct)).ToHttpResult())
            .WithName("GetPlanOffer")
            .Produces<PlanOfferResponse>();

        purchases.MapPost("/", async (ClaimsPrincipal user, StartPlanPurchaseCommand command, StartPlanPurchaseHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), command, ct)).ToHttpResult())
            .AddEndpointFilter<ValidationFilter<StartPlanPurchaseCommand>>()
            .RequireRateLimiting(RateLimitingConfiguration.SitePurchasePolicy)
            .WithName("StartPlanPurchase")
            .Produces<StartedPurchaseResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        // From the wallet (18.5): no bank in between, so the answer is the plan itself. The body names no
        // member and no wallet: both are the signed-in account's own.
        purchases.MapPost("/from-wallet", async (ClaimsPrincipal user, BuyPlanFromWalletCommand command, BuyPlanFromWalletHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), command, ct)).ToHttpResult())
            .AddEndpointFilter<ValidationFilter<BuyPlanFromWalletCommand>>()
            .RequireRateLimiting(RateLimitingConfiguration.SitePurchasePolicy)
            .WithName("BuyPlanFromWallet")
            .Produces<BoughtFromWalletResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        // Charging that wallet (18.6): paid at the bank like a plan, and asked about at the same address.
        app.MapPost($"{SitePaths.Root}/me/wallet/charges", async (ClaimsPrincipal user, StartWalletChargeCommand command, StartWalletChargeHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), command, ct)).ToHttpResult())
            .WithTags("Site purchases")
            .RequireAuthorization(Policies.SiteMember)
            .AddEndpointFilter<ValidationFilter<StartWalletChargeCommand>>()
            .RequireRateLimiting(RateLimitingConfiguration.SitePurchasePolicy)
            .WithName("StartWalletCharge")
            .Produces<StartedChargeResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        // What they owe (17.7): at the bank, asked about at the same address as a plan, or from the wallet.
        var debt = app.MapGroup($"{SitePaths.Root}/me/debt")
            .WithTags("Site purchases")
            .RequireAuthorization(Policies.SiteMember)
            .RequireRateLimiting(RateLimitingConfiguration.SitePurchasePolicy)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        debt.MapPost("/payments", async (ClaimsPrincipal user, StartDebtPaymentCommand command, StartDebtPaymentHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), command, ct)).ToHttpResult())
            .AddEndpointFilter<ValidationFilter<StartDebtPaymentCommand>>()
            .WithName("StartDebtPayment")
            .Produces<StartedDebtPaymentResponse>();

        debt.MapPost("/from-wallet", async (ClaimsPrincipal user, PayDebtFromWalletCommand command, PayDebtFromWalletHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), command, ct)).ToHttpResult())
            .AddEndpointFilter<ValidationFilter<PayDebtFromWalletCommand>>()
            .WithName("PayDebtFromWallet")
            .Produces<DebtPaidFromWalletResponse>();

        purchases.MapGet("/{purchaseId:guid}", async (Guid purchaseId, ClaimsPrincipal user, GetMyPurchaseHandler handler, CancellationToken ct) =>
                (await handler.Handle(SiteUser.AccountId(user), purchaseId, ct)).ToHttpResult())
            .WithName("GetMyPurchase")
            .Produces<MyPurchaseResponse>();

        // Zarinpal adds «Authority» and «Status» to the address. Status is what the browser claims,
        // so it decides nothing: the gateway is asked. The answer is always a redirect into the app,
        // where the member, signed in, sees what became of the purchase. «NOK» goes with it as a word
        // for that page, since a cancelled payment may stay «in bank» at Zarinpal (seen in its sandbox,
        // 1405/10/03), and the page would otherwise say «not known yet» to someone who knows.
        app.MapGet(ReturnPath, async (string? authority, string? status, ReturnFromGatewayHandler handler, IOptions<OnlinePaymentOptions> options) =>
            {
                // Not the request's token: a member who closes the page now has already paid.
                var returned = await handler.Handle(authority, CancellationToken.None);

                if (string.IsNullOrEmpty(options.Value.ResultUrl))
                {
                    return Results.NotFound();
                }

                var resultUrl = options.Value.ResultUrl.TrimEnd('/');

                if (returned is null)
                {
                    return Results.Redirect(resultUrl);
                }

                var words = new List<string>();
                if (returned.Purpose == OnlinePaymentPurpose.WalletCharge)
                {
                    words.Add(ChargeQuery);
                }
                else if (returned.Purpose == OnlinePaymentPurpose.Debt)
                {
                    words.Add(DebtQuery);
                }

                if (string.Equals(status, NotPaidStatus, StringComparison.OrdinalIgnoreCase))
                {
                    words.Add(CancelledQuery);
                }

                var query = words.Count == 0 ? string.Empty : $"?{string.Join('&', words)}";

                return Results.Redirect($"{resultUrl}/{returned.Id}{query}");
            })
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitingConfiguration.SitePaymentReturnPolicy)
            .ExcludeFromDescription()
            .WithName("ReturnFromPaymentGateway");

        return app;
    }
}
