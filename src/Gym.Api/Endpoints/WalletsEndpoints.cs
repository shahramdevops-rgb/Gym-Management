using Gym.Api.Authorization;
using Gym.Api.Common;
using Gym.Api.Filters;
using Gym.Application.Common.Paging;
using Gym.Application.Wallets;
using Gym.Application.Wallets.ChargeWallet;
using Gym.Application.Wallets.GetMemberWallet;
using Gym.Application.Wallets.GetWalletSettings;
using Gym.Application.Wallets.ListWalletMovements;
using Gym.Application.Wallets.UpdateWalletSettings;
using Gym.Application.Wallets.WithdrawFromWallet;

namespace Gym.Api.Endpoints;

/// <summary>
/// The members' wallets at the desk (BUSINESS_RULES.md §18). Charging one and seeing what is on it is
/// front-desk work; giving money back and the settings are the Owner's. Paying from a wallet has no
/// endpoint of its own: it is the method <c>Wallet</c> of every payment on a member's item.
/// </summary>
/// <remarks>
/// Each endpoint names its own policy rather than inheriting one from the group, so a new endpoint
/// here cannot quietly get the wrong one (the lesson of task 6.5.1).
/// </remarks>
public static class WalletsEndpoints
{
    public static IEndpointRouteBuilder MapWalletsEndpoints(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        MapSettings(app);
        MapMemberWallet(app);

        return app;
    }

    private static void MapSettings(IEndpointRouteBuilder app)
    {
        var settings = app.MapGroup("/api/wallet-settings")
            .WithTags("Wallets")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        settings.MapGet("/", async (GetWalletSettingsHandler handler, CancellationToken ct) =>
                Results.Ok(await handler.Handle(ct)))
            .RequireAuthorization(Policies.StaffOrOwner)
            .WithName("GetWalletSettings")
            .Produces<WalletSettingsResponse>();

        settings.MapPut("/", async (UpdateWalletSettingsCommand command, UpdateWalletSettingsHandler handler, CancellationToken ct) =>
                (await handler.Handle(command, ct)).ToHttpResult())
            .RequireAuthorization(Policies.OwnerOnly)
            .AddEndpointFilter<ValidationFilter<UpdateWalletSettingsCommand>>()
            .WithName("UpdateWalletSettings")
            .Produces<WalletSettingsResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
    }

    private static void MapMemberWallet(IEndpointRouteBuilder app)
    {
        var wallet = app.MapGroup("/api/members/{memberId:guid}/wallet")
            .WithTags("Wallets")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        wallet.MapGet("/", async (Guid memberId, GetMemberWalletHandler handler, CancellationToken ct) =>
                (await handler.Handle(memberId, ct)).ToHttpResult())
            .RequireAuthorization(Policies.StaffOrOwner)
            .WithName("GetMemberWallet")
            .Produces<MemberWalletResponse>();

        wallet.MapGet("/movements", async (Guid memberId, [AsParameters] ListWalletMovementsQuery query, ListWalletMovementsHandler handler, CancellationToken ct) =>
                (await handler.Handle(memberId, query, ct)).ToHttpResult())
            .RequireAuthorization(Policies.StaffOrOwner)
            .AddEndpointFilter<ValidationFilter<ListWalletMovementsQuery>>()
            .WithName("ListWalletMovements")
            .Produces<PagedResponse<WalletMovementResponse>>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        wallet.MapPost("/charges", async (Guid memberId, ChargeWalletCommand command, ChargeWalletHandler handler, CancellationToken ct) =>
                (await handler.Handle(memberId, command, ct)).ToHttpResult(change => Created(memberId, change)))
            .RequireAuthorization(Policies.StaffOrOwner)
            .AddEndpointFilter<ValidationFilter<ChargeWalletCommand>>()
            .WithName("ChargeWallet")
            .Produces<WalletChangeResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        wallet.MapPost("/withdrawals", async (Guid memberId, WithdrawFromWalletCommand command, WithdrawFromWalletHandler handler, CancellationToken ct) =>
                (await handler.Handle(memberId, command, ct)).ToHttpResult(change => Created(memberId, change)))
            .RequireAuthorization(Policies.OwnerOnly)
            .AddEndpointFilter<ValidationFilter<WithdrawFromWalletCommand>>()
            .WithName("WithdrawFromWallet")
            .Produces<WalletChangeResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);
    }

    /// <summary>The new row has no page of its own; it is one of the wallet's movements.</summary>
    private static IResult Created(Guid memberId, WalletChangeResponse change) =>
        Results.Created($"/api/members/{memberId}/wallet/movements", change);
}
