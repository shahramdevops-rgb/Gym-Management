using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Gym.Api.IntegrationTests.Auth;
using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Application.Common.Paging;
using Gym.Application.Wallets;
using Gym.Application.Wallets.ListWalletMovements;
using Gym.Domain.Audit;
using Gym.Domain.Members;
using Gym.Domain.Payments;
using Gym.Domain.Subscriptions;
using Gym.Infrastructure.Identity;
using Gym.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

namespace Gym.Api.IntegrationTests.Payments;

/// <summary>
/// The wallet at the desk (BUSINESS_RULES.md §18, roadmap 18.3): the Owner's switch and limits,
/// charging, giving a balance back, and its movements. Paying from it is
/// <see cref="WalletSpendingEndpointTests"/>.
/// </summary>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class WalletEndpointTests(DatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    private const string SettingsPath = "/api/wallet-settings";

    private static int _phoneSuffix;

    // ---- The seeded row ----

    [Fact]
    public void Migration_SeedsOneRowSwitchedOffWithNoLimit()
    {
        var row = Fixture.WalletSettingsAfterMigration.ShouldHaveSingleItem();

        row.Id.ShouldBe(WalletSettings.TheId);
        row.IsEnabled.ShouldBeFalse();
        row.SetLimits.ShouldBe(0);
    }

    [Theory]
    [InlineData("INSERT INTO wallet_settings (id, is_enabled, created_at) VALUES (gen_random_uuid(), false, now())", "ck_wallet_settings_single_row")]
    [InlineData("UPDATE wallet_settings SET is_enabled = true", "ck_wallet_settings_on_needs_limits")]
    [InlineData("UPDATE wallet_settings SET is_enabled = true, min_charge = 1, max_charge = 2", "ck_wallet_settings_on_needs_limits")]
    [InlineData("UPDATE wallet_settings SET min_charge = 0", "ck_wallet_settings_limits")]
    [InlineData("UPDATE wallet_settings SET min_charge = 3, max_charge = 2", "ck_wallet_settings_limits")]
    [InlineData("UPDATE wallet_settings SET max_charge = 3, max_balance = 2", "ck_wallet_settings_limits")]
    public async Task Database_SettingsOffTheRule_AreRefused(string sql, string constraint)
    {
        var exception = await Should.ThrowAsync<PostgresException>(() => ExecuteAsync(sql));

        exception.ConstraintName.ShouldBe(constraint);
    }

    // ---- The settings ----

    [Fact]
    public async Task GetSettings_AsStaff_SaysWhetherAndHowMuchTheDeskMayCharge()
    {
        var (staff, token) = await SignInAsync("staff", Roles.Staff);
        await TestPlans.SetPricesAsync(Fixture, sessionPrice: 100_000m);

        var settings = await ReadAsync<WalletSettingsResponse>(await SendAsync(staff, token, HttpMethod.Get, SettingsPath));

        settings.IsEnabled.ShouldBeFalse();
        settings.MinCharge.ShouldBeNull();
        settings.LargestPlanPrice.ShouldBe(3_000_000m);
    }

    [Fact]
    public async Task UpdateSettings_AsOwner_SetsThemAndTheAuditLogKeepsTheOldOnes()
    {
        var (owner, token) = await SignInAsync("owner", Roles.Owner);
        var before = await GetSettingsAsync(owner, token);

        var updated = await ReadAsync<WalletSettingsResponse>(await UpdateSettingsAsync(
            owner, token, new { isEnabled = true, isOnlineEnabled = true, minCharge = 100_000, maxCharge = 2_000_000, maxBalance = 5_000_000, version = before.Version }));

        updated.ShouldBe(await GetSettingsAsync(owner, token));
        updated.IsEnabled.ShouldBeTrue();
        updated.IsOnlineEnabled.ShouldBeTrue();
        (updated.MinCharge, updated.MaxCharge, updated.MaxBalance).ShouldBe((100_000m, 2_000_000m, 5_000_000m));

        await using var scope = Fixture.CreateScope();
        var log = await scope.ServiceProvider.GetRequiredService<AppDbContext>().AuditLogs
            .SingleAsync(entry => entry.EntityType == nameof(WalletSettings), TestContext.Current.CancellationToken);
        log.Action.ShouldBe(AuditAction.Update);
    }

    [Fact]
    public async Task UpdateSettings_WhatTheRulesRefuse_SaysWhichRule()
    {
        var (owner, token) = await SignInAsync("owner", Roles.Owner);
        await TestPlans.SetPricesAsync(Fixture, sessionPrice: 100_000m);
        var version = (await GetSettingsAsync(owner, token)).Version;

        await RefusedAsync(new { isEnabled = true, minCharge = 100_000, version }, HttpStatusCode.BadRequest, "Wallet.LimitsRequired");
        await RefusedAsync(
            new { isEnabled = false, minCharge = 3, maxCharge = 2, version }, HttpStatusCode.BadRequest, "Wallet.MinChargeAboveMax");
        await RefusedAsync(
            new { isEnabled = false, maxCharge = 5_000_000, maxBalance = 4_000_000, version },
            HttpStatusCode.BadRequest, "Wallet.MaxChargeAboveMaxBalance");
        await RefusedAsync(
            new { isEnabled = false, maxBalance = 2_999_999, version },
            HttpStatusCode.UnprocessableEntity, "Wallet.MaxBalanceBelowLargestPlan");
        await RefusedAsync(
            new { isEnabled = false, version = version + 1 }, HttpStatusCode.Conflict, "Wallet.SettingsChangedConcurrently");

        async Task RefusedAsync(object body, HttpStatusCode status, string code)
        {
            using var response = await UpdateSettingsAsync(owner, token, body);
            response.StatusCode.ShouldBe(status, code);
            (await response.ReadErrorCodeAsync()).ShouldBe(code);
        }
    }

    [Fact]
    public async Task GetSettings_AfterTheFirstCharge_SaysTheWalletIsUsedEvenSwitchedOff()
    {
        // The panel keeps showing what was done with the wallet once it is off again (roadmap 18.4).
        var (staff, token) = await SignInAsync("staff", Roles.Staff);
        await TestWallets.ConfigureAsync(Fixture);
        var member = await AddMemberAsync();
        (await GetSettingsAsync(staff, token)).IsUsed.ShouldBeFalse();

        await TestWallets.ChargeOkAsync(staff, token, member.Id, 200_000m);
        await TestWallets.ConfigureAsync(Fixture, isEnabled: false);

        (await GetSettingsAsync(staff, token)).IsUsed.ShouldBeTrue();
    }

    [Fact]
    public async Task UpdateSettings_ALimitOfZero_NamesTheBox()
    {
        var (owner, token) = await SignInAsync("owner", Roles.Owner);
        var version = (await GetSettingsAsync(owner, token)).Version;

        using var response = await UpdateSettingsAsync(owner, token, new { isEnabled = false, minCharge = 0, version });

        (await FieldCodeAsync(response, "minCharge")).ShouldBe("Payments.AmountNotPositive");
    }

    [Fact]
    public async Task UpdateSettings_AsStaff_Returns403()
    {
        var (staff, token) = await SignInAsync("staff", Roles.Staff);

        using var response = await UpdateSettingsAsync(staff, token, new { isEnabled = false, version = 0 });

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    // ---- Charging ----

    [Fact]
    public async Task Charge_AsStaff_PutsTheMoneyOnTheWalletAsAPaymentOnNoItem()
    {
        var (staff, token) = await SignInAsync("staff", Roles.Staff);
        await TestWallets.ConfigureAsync(Fixture);
        var member = await AddMemberAsync();
        await TestWallets.ChargeOkAsync(staff, token, member.Id, 300_000m);

        using var response = await TestWallets.ChargeAsync(staff, token, member.Id, 500_000m, "Card", "123456");

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var charge = await ReadAsync<WalletChangeResponse>(response);
        (charge.Amount, charge.Method, charge.ReferenceNumber, charge.Balance)
            .ShouldBe((500_000m, PaymentMethod.Card, "123456", 800_000m));
        (await TestWallets.BalanceAsync(staff, token, member.Id)).ShouldBe(800_000m);

        var stored = await StoredPaymentAsync(charge.PaymentId);
        (stored.Kind, stored.WalletMemberId, stored.SubscriptionId, stored.CafeOrderId, stored.ServiceChargeId)
            .ShouldBe((PaymentKind.Payment, member.Id, null, null, null));
    }

    [Fact]
    public async Task Charge_MemberWithADebt_ChargesAndLeavesTheDebtAlone()
    {
        var (staff, token) = await SignInAsync("staff", Roles.Staff);
        await TestWallets.ConfigureAsync(Fixture);
        var (member, _) = await AddMemberWithPlanAsync();

        await TestWallets.ChargeOkAsync(staff, token, member.Id, 2_000_000m);

        using var debt = await SendAsync(staff, token, HttpMethod.Get, $"/api/members/{member.Id}/debt");
        (await JsonAsync(debt)).RootElement.GetProperty("total").GetDecimal().ShouldBe(1_200_000m);
        (await TestWallets.BalanceAsync(staff, token, member.Id)).ShouldBe(2_000_000m);
    }

    [Fact]
    public async Task Charge_BeforeTheOwnerSwitchesItOn_Returns422AndWritesNothing()
    {
        // What makes a rollback safe after the release (roadmap 18.7): with the switch off, no wallet
        // row can come into being.
        var (owner, token) = await SignInAsync("owner", Roles.Owner);
        var member = await AddMemberAsync();

        await ChargeRefusedAsync(owner, token, member.Id, 500_000m, "Wallet.Off");

        await using var scope = Fixture.CreateScope();
        (await scope.ServiceProvider.GetRequiredService<AppDbContext>().Payments
            .AnyAsync(TestContext.Current.CancellationToken)).ShouldBeFalse();
    }

    [Fact]
    public async Task Charge_OutsideTheLimits_SaysWhichOne()
    {
        var (staff, token) = await SignInAsync("staff", Roles.Staff);
        await TestWallets.ConfigureAsync(Fixture, minCharge: 100_000m, maxCharge: 2_000_000m, maxBalance: 3_000_000m);
        var member = await AddMemberAsync();

        await ChargeRefusedAsync(staff, token, member.Id, 99_999m, "Wallet.ChargeTooSmall");
        await ChargeRefusedAsync(staff, token, member.Id, 2_000_001m, "Wallet.ChargeTooLarge");

        await TestWallets.ChargeOkAsync(staff, token, member.Id, 2_000_000m);
        await ChargeRefusedAsync(staff, token, member.Id, 1_000_001m, "Wallet.BalanceTooLarge");
        await TestWallets.ChargeOkAsync(staff, token, member.Id, 1_000_000m);
    }

    [Fact]
    public async Task Charge_PricesPassedTheMaxBalanceSince_StillLetsTheWalletHoldTheLargestPlan()
    {
        var (staff, token) = await SignInAsync("staff", Roles.Staff);
        await TestWallets.ConfigureAsync(Fixture, maxCharge: 3_000_000m, maxBalance: 3_000_000m);
        await TestPlans.SetPricesAsync(Fixture, sessionPrice: 150_000m);
        var member = await AddMemberAsync();

        await TestWallets.ChargeOkAsync(staff, token, member.Id, 3_000_000m);
        await TestWallets.ChargeOkAsync(staff, token, member.Id, 1_500_000m);

        await ChargeRefusedAsync(staff, token, member.Id, 1_000m, "Wallet.BalanceTooLarge");
    }

    [Fact]
    public async Task Charge_DeactivatedMember_Returns422Inactive()
    {
        var (owner, token) = await SignInAsync("owner", Roles.Owner);
        await TestWallets.ConfigureAsync(Fixture);
        var member = await AddMemberAsync(isActive: false);

        await ChargeRefusedAsync(owner, token, member.Id, 500_000m, "Members.Inactive");
    }

    [Fact]
    public async Task Charge_UnknownMember_Returns404()
    {
        var (staff, token) = await SignInAsync("staff", Roles.Staff);
        await TestWallets.ConfigureAsync(Fixture);

        using var response = await TestWallets.ChargeAsync(staff, token, Guid.CreateVersion7(), 500_000m);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await response.ReadErrorCodeAsync()).ShouldBe("Members.NotFound");
    }

    [Fact]
    public async Task Charge_SeveralAtOnce_NeverPassTheMaxBalance()
    {
        var (staff, token) = await SignInAsync("staff", Roles.Staff);
        await TestWallets.ConfigureAsync(Fixture, maxCharge: 1_000_000m, maxBalance: 2_500_000m);
        var member = await AddMemberAsync();

        var statuses = await StatusesAsync(Enumerable.Range(0, 5)
            .Select(_ => TestWallets.ChargeAsync(staff, token, member.Id, 1_000_000m)));

        statuses.Count(status => status == HttpStatusCode.Created).ShouldBe(2);
        (await TestWallets.BalanceAsync(staff, token, member.Id)).ShouldBe(2_000_000m);
    }

    [Fact]
    public async Task Charge_TheSameRequestAgain_Returns409AndWritesItOnce()
    {
        // The answer was lost and the desk pressed the button again. The wallet is full after the first,
        // so the second also shows that it hears "already entered", not that there is no room.
        var (staff, token) = await SignInAsync("staff", Roles.Staff);
        await TestWallets.ConfigureAsync(Fixture, maxCharge: 500_000m, maxBalance: 500_000m);
        var member = await AddMemberAsync();
        var requestId = Guid.CreateVersion7();
        using var first = await TestWallets.ChargeAsync(staff, token, member.Id, 500_000m, requestId: requestId);

        using var second = await TestWallets.ChargeAsync(staff, token, member.Id, 500_000m, requestId: requestId);

        first.StatusCode.ShouldBe(HttpStatusCode.Created);
        second.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await second.ReadErrorCodeAsync()).ShouldBe("Wallet.AlreadyEntered");
        (await TestWallets.BalanceAsync(staff, token, member.Id)).ShouldBe(500_000m);
    }

    [Theory]
    [InlineData(600_000, "Cash")]
    [InlineData(500_000, "Card")]
    public async Task Charge_TheSameRequestCorrectedMeanwhile_SaysTheFirstOneWasEntered(int amount, string method)
    {
        // "Already entered" alone would let the desk believe that the corrected one is on the wallet.
        var (staff, token) = await SignInAsync("staff", Roles.Staff);
        await TestWallets.ConfigureAsync(Fixture);
        var member = await AddMemberAsync();
        var requestId = Guid.CreateVersion7();
        using var first = await TestWallets.ChargeAsync(staff, token, member.Id, 500_000m, requestId: requestId);
        first.EnsureSuccessStatusCode();

        using var second = await TestWallets.ChargeAsync(staff, token, member.Id, amount, method: method, requestId: requestId);

        second.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await second.ReadErrorCodeAsync()).ShouldBe("Wallet.AlreadyEnteredDifferently");
        (await TestWallets.BalanceAsync(staff, token, member.Id)).ShouldBe(500_000m);
    }

    [Fact]
    public async Task Charge_TheSameRequestAfterTheMemberWasDeactivated_StillSaysItWasEntered()
    {
        var (owner, token) = await SignInAsync("owner", Roles.Owner);
        await TestWallets.ConfigureAsync(Fixture);
        var member = await AddMemberAsync();
        var requestId = Guid.CreateVersion7();
        using var first = await TestWallets.ChargeAsync(owner, token, member.Id, 500_000m, requestId: requestId);
        first.EnsureSuccessStatusCode();
        using var deactivated = await SendAsync(owner, token, HttpMethod.Post, $"/api/members/{member.Id}/deactivate");
        deactivated.EnsureSuccessStatusCode();

        using var second = await TestWallets.ChargeAsync(owner, token, member.Id, 500_000m, requestId: requestId);

        (await second.ReadErrorCodeAsync()).ShouldBe("Wallet.AlreadyEntered");
    }

    [Fact]
    public async Task Charge_TheSameRequestSeveralTimesAtOnce_WritesItOnce()
    {
        var (staff, token) = await SignInAsync("staff", Roles.Staff);
        await TestWallets.ConfigureAsync(Fixture);
        var member = await AddMemberAsync();
        var requestId = Guid.CreateVersion7();

        var statuses = await StatusesAsync(Enumerable.Range(0, 5)
            .Select(_ => TestWallets.ChargeAsync(staff, token, member.Id, 200_000m, requestId: requestId)));

        statuses.Count(status => status == HttpStatusCode.Created).ShouldBe(1);
        statuses.Count(status => status == HttpStatusCode.Conflict).ShouldBe(4);
        (await TestWallets.BalanceAsync(staff, token, member.Id)).ShouldBe(200_000m);
    }

    [Fact]
    public async Task Charge_TheSameAmountTwiceForReal_WritesBoth()
    {
        var (staff, token) = await SignInAsync("staff", Roles.Staff);
        await TestWallets.ConfigureAsync(Fixture);
        var member = await AddMemberAsync();

        await TestWallets.ChargeOkAsync(staff, token, member.Id, 200_000m);
        await TestWallets.ChargeOkAsync(staff, token, member.Id, 200_000m);

        (await TestWallets.BalanceAsync(staff, token, member.Id)).ShouldBe(400_000m);
    }

    [Fact]
    public async Task Charge_WithoutARequestId_Returns400()
    {
        var (staff, token) = await SignInAsync("staff", Roles.Staff);
        await TestWallets.ConfigureAsync(Fixture);
        var member = await AddMemberAsync();

        using var response = await TestWallets.ChargeAsync(staff, token, member.Id, 200_000m, requestId: Guid.Empty);

        (await FieldCodeAsync(response, "requestId")).ShouldBe("Wallet.RequestIdRequired");
    }

    [Fact]
    public async Task Database_TheSameRequestIdTwice_IsRefused()
    {
        var user = await TestUsers.CreateAsync(Fixture, userName: "receiver");
        var member = await AddMemberAsync();
        var requestId = Guid.CreateVersion7();
        await SaveAsync(Payment.RegisterWalletCharge(
            member.Id, 100_000m, PaymentMethod.Cash, null, user.Id, DateTimeOffset.UtcNow, requestId).Value);

        var exception = await Should.ThrowAsync<DbUpdateException>(() => SaveAsync(Payment.RegisterWalletCharge(
            member.Id, 100_000m, PaymentMethod.Cash, null, user.Id, DateTimeOffset.UtcNow, requestId).Value));

        exception.InnerException.ShouldBeOfType<PostgresException>().ConstraintName.ShouldBe("ix_payments_wallet_request_id");
    }

    [Fact]
    public async Task Database_ARequestIdOnAnItemsPayment_IsRefused()
    {
        var user = await TestUsers.CreateAsync(Fixture, userName: "receiver");
        var (_, plan) = await AddMemberWithPlanAsync();
        await SaveAsync(Payment.RegisterForSubscription(
            plan.Id, 100_000m, PaymentMethod.Cash, null, user.Id, DateTimeOffset.UtcNow, walletMemberId: null).Value);

        var exception = await Should.ThrowAsync<PostgresException>(
            () => ExecuteAsync("UPDATE payments SET wallet_request_id = gen_random_uuid()"));

        exception.ConstraintName.ShouldBe("ck_payments_wallet_request_only_for_wallet");
    }

    // ---- Giving back ----

    [Fact]
    public async Task Withdraw_TheSameRequestAgain_Returns409AndTakesItOffOnce()
    {
        // All of the balance, so the second also shows that it hears "already entered", not that there
        // is not enough left.
        var (owner, token) = await SignInAsync("owner", Roles.Owner);
        await TestWallets.ConfigureAsync(Fixture);
        var member = await AddMemberAsync();
        await TestWallets.ChargeOkAsync(owner, token, member.Id, 500_000m);
        var requestId = Guid.CreateVersion7();
        using var first = await WithdrawAsync(owner, token, member.Id, 500_000m, requestId: requestId);

        using var second = await WithdrawAsync(owner, token, member.Id, 500_000m, requestId: requestId);

        first.StatusCode.ShouldBe(HttpStatusCode.Created);
        second.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await second.ReadErrorCodeAsync()).ShouldBe("Wallet.AlreadyEntered");
        (await TestWallets.BalanceAsync(owner, token, member.Id)).ShouldBe(0m);
    }

    [Fact]
    public async Task Withdraw_AsOwner_TakesItOffWithTheReason()
    {
        var (owner, token) = await SignInAsync("owner", Roles.Owner);
        await TestWallets.ConfigureAsync(Fixture);
        var member = await AddMemberAsync();
        await TestWallets.ChargeOkAsync(owner, token, member.Id, 1_000_000m);

        using var response = await WithdrawAsync(owner, token, member.Id, 400_000m, method: "BankTransfer");

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var withdrawal = await ReadAsync<WalletChangeResponse>(response);
        withdrawal.Balance.ShouldBe(600_000m);
        (await TestWallets.BalanceAsync(owner, token, member.Id)).ShouldBe(600_000m);

        var stored = await StoredPaymentAsync(withdrawal.PaymentId);
        (stored.Kind, stored.Method, stored.WalletMemberId, stored.Reason)
            .ShouldBe((PaymentKind.Refund, PaymentMethod.BankTransfer, member.Id, "درخواست عضو"));
    }

    [Fact]
    public async Task Withdraw_SwitchedOffAndMemberDeactivated_StillGivesTheirMoneyBack()
    {
        var (owner, token) = await SignInAsync("owner", Roles.Owner);
        await TestWallets.ConfigureAsync(Fixture);
        var member = await AddMemberAsync();
        await TestWallets.ChargeOkAsync(owner, token, member.Id, 1_000_000m);
        await TestWallets.ConfigureAsync(Fixture, isEnabled: false);
        using var deactivated = await SendAsync(owner, token, HttpMethod.Post, $"/api/members/{member.Id}/deactivate");
        deactivated.EnsureSuccessStatusCode();

        using var response = await WithdrawAsync(owner, token, member.Id, 1_000_000m);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await TestWallets.BalanceAsync(owner, token, member.Id)).ShouldBe(0m);
    }

    [Fact]
    public async Task Withdraw_MoreThanTheBalance_Returns422AndTakesNothing()
    {
        var (owner, token) = await SignInAsync("owner", Roles.Owner);
        await TestWallets.ConfigureAsync(Fixture);
        var member = await AddMemberAsync();
        await TestWallets.ChargeOkAsync(owner, token, member.Id, 1_000_000m);

        using var response = await WithdrawAsync(owner, token, member.Id, 1_000_001m);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await response.ReadErrorCodeAsync()).ShouldBe("Wallet.NotEnoughBalance");
        (await TestWallets.BalanceAsync(owner, token, member.Id)).ShouldBe(1_000_000m);
    }

    [Fact]
    public async Task Withdraw_NoReason_Returns400OnTheReason()
    {
        var (owner, token) = await SignInAsync("owner", Roles.Owner);
        var member = await AddMemberAsync();

        using var response = await WithdrawAsync(owner, token, member.Id, 1_000m, reason: "");

        (await FieldCodeAsync(response, "reason")).ShouldBe("Payments.RefundReasonRequired");
    }

    [Fact]
    public async Task Withdraw_AsStaff_Returns403()
    {
        var (staff, token) = await SignInAsync("staff", Roles.Staff);
        var member = await AddMemberAsync();

        using var response = await WithdrawAsync(staff, token, member.Id, 1_000m);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    // ---- The balance and the movements ----

    [Fact]
    public async Task Wallet_UnknownMember_Returns404()
    {
        var (staff, token) = await SignInAsync("staff", Roles.Staff);

        using var wallet = await SendAsync(staff, token, HttpMethod.Get, $"/api/members/{Guid.CreateVersion7()}/wallet");
        using var movements = await SendAsync(staff, token, HttpMethod.Get, $"/api/members/{Guid.CreateVersion7()}/wallet/movements");

        wallet.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        movements.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Movements_EachKind_SaysWhatItWasForAndWhatWasLeft()
    {
        var (staff, token) = await SignInAsync("staff", Roles.Staff);
        var (member, plan) = await AddMemberWithPlanAsync();
        var (other, _) = await AddMemberWithPlanAsync();
        await SaveFiveMovementsAsync(member.Id, plan.Id, other.Id);

        var page = await MovementsAsync(staff, token, member.Id);

        page.TotalCount.ShouldBe(5);
        page.Items.Select(row => (row.Kind, row.Amount, row.BalanceAfter, row.TargetKind, row.TargetId)).ShouldBe(
        [
            (WalletMovementKind.Withdrawal, 200_000m, 500_000m, PaymentTargetKind.Wallet, member.Id),
            (WalletMovementKind.Spent, 300_000m, 700_000m, PaymentTargetKind.Subscription, plan.Id),
            (WalletMovementKind.Returned, 700_000m, 1_000_000m, PaymentTargetKind.Subscription, plan.Id),
            (WalletMovementKind.Spent, 700_000m, 300_000m, PaymentTargetKind.Subscription, plan.Id),
            (WalletMovementKind.Charge, 1_000_000m, 1_000_000m, PaymentTargetKind.Wallet, member.Id),
        ]);
        page.Items[0].Reason.ShouldBe("درخواست عضو");
        page.Items[1].SubscriptionPlan.ShouldNotBeNull().TotalSessions.ShouldBe(12);
        page.Items[4].Method.ShouldBe(PaymentMethod.Card);
        (await TestWallets.BalanceAsync(staff, token, member.Id)).ShouldBe(page.Items[0].BalanceAfter);
    }

    [Fact]
    public async Task Movements_PageByPage_CarryTheSameBalancesAsOnePage()
    {
        var (staff, token) = await SignInAsync("staff", Roles.Staff);
        var (member, plan) = await AddMemberWithPlanAsync();
        var (other, _) = await AddMemberWithPlanAsync();
        await SaveFiveMovementsAsync(member.Id, plan.Id, other.Id);
        var whole = await MovementsAsync(staff, token, member.Id);

        var pages = new List<WalletMovementResponse>();
        for (var number = 1; number <= 3; number++)
        {
            pages.AddRange((await MovementsAsync(staff, token, member.Id, $"?page={number}&pageSize=2")).Items);
        }

        pages.ShouldBe(whole.Items);
        (await MovementsAsync(staff, token, member.Id, "?page=9&pageSize=2")).Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task Movements_SeveralAtOneMoment_StillAddUpToTheBalance()
    {
        // The rows of one «تسویه یکجا» share their moment to the tick.
        var (staff, token) = await SignInAsync("staff", Roles.Staff);
        var (member, plan) = await AddMemberWithPlanAsync();
        var user = await TestUsers.CreateAsync(Fixture, userName: "receiver");
        var moment = DateTimeOffset.UtcNow;
        await SaveAsync(
            Payment.RegisterWalletCharge(member.Id, 1_000_000m, PaymentMethod.Cash, null, user.Id, moment.AddMinutes(-1), Guid.CreateVersion7()).Value,
            Spend(100_000m),
            Spend(200_000m),
            Spend(300_000m));

        var single = new List<WalletMovementResponse>();
        for (var number = 1; number <= 4; number++)
        {
            single.AddRange((await MovementsAsync(staff, token, member.Id, $"?page={number}&pageSize=1")).Items);
        }

        single.Select(row => row.Id).Distinct().Count().ShouldBe(4);
        single[0].BalanceAfter.ShouldBe(400_000m);
        for (var i = 0; i < 3; i++)
        {
            single[i].BalanceAfter.ShouldBe(single[i + 1].BalanceAfter - single[i].Amount);
        }

        Payment Spend(decimal amount) => Payment.RegisterForSubscription(
            plan.Id, amount, PaymentMethod.Wallet, null, user.Id, moment, member.Id).Value;
    }

    // ---- Helpers ----

    /// <summary>One member's five movements a minute apart, and another's charge that is none of them.</summary>
    private async Task SaveFiveMovementsAsync(Guid memberId, Guid planId, Guid otherId)
    {
        var user = await TestUsers.CreateAsync(Fixture, userName: "receiver");
        var first = DateTimeOffset.UtcNow.AddHours(-1);

        await SaveAsync(
            Payment.RegisterWalletCharge(memberId, 1_000_000m, PaymentMethod.Card, null, user.Id, first, Guid.CreateVersion7()).Value,
            Payment.RegisterForSubscription(planId, 700_000m, PaymentMethod.Wallet, null, user.Id, first.AddMinutes(1), memberId).Value,
            Payment.RegisterWalletCharge(otherId, 9_000_000m, PaymentMethod.Card, null, user.Id, first.AddMinutes(1), Guid.CreateVersion7()).Value,
            Payment.RegisterRefundForSubscription(
                planId, 700_000m, PaymentMethod.Wallet, null, "انصراف", user.Id, first.AddMinutes(2), memberId).Value,
            Payment.RegisterForSubscription(planId, 300_000m, PaymentMethod.Wallet, null, user.Id, first.AddMinutes(3), memberId).Value,
            Payment.RegisterWalletWithdrawal(
                memberId, 200_000m, PaymentMethod.Cash, null, "درخواست عضو", user.Id, first.AddMinutes(4), Guid.CreateVersion7()).Value);
    }

    private async Task<(HttpClient Client, string Token)> SignInAsync(string userName, string role)
    {
        await TestUsers.CreateWithOwnPasswordAsync(Fixture, userName: userName, role: role);
        var client = Fixture.CreateClient();

        return (client, await client.LoginForAccessTokenAsync(userName, TestUsers.Password));
    }

    private async Task<Member> AddMemberAsync(bool isActive = true)
    {
        var suffix = Interlocked.Increment(ref _phoneSuffix);
        var member = TestMembers.Seed($"عضو {suffix}", $"+98917{suffix:D7}");
        if (!isActive)
        {
            member.Deactivate();
        }

        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Members.Add(member);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        return member;
    }

    /// <summary>A member with an unpaid plan of 12 sessions for 1,200,000.</summary>
    private async Task<(Member Member, Subscription Plan)> AddMemberWithPlanAsync()
    {
        var member = await AddMemberAsync();
        var plan = Subscription.CreateMembership(member.Id, 12, 100_000m, new DateOnly(2026, 12, 1)).Value;

        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Subscriptions.Add(plan);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        return (member, plan);
    }

    private async Task SaveAsync(params Payment[] payments)
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Payments.AddRange(payments);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task<Payment> StoredPaymentAsync(Guid id)
    {
        await using var scope = Fixture.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Payments.AsNoTracking()
            .SingleAsync(payment => payment.Id == id, TestContext.Current.CancellationToken);
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(Fixture.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    private static async Task ChargeRefusedAsync(HttpClient client, string token, Guid memberId, decimal amount, string code)
    {
        using var response = await TestWallets.ChargeAsync(client, token, memberId, amount);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity, code);
        (await response.ReadErrorCodeAsync()).ShouldBe(code);
    }

    private static Task<HttpResponseMessage> WithdrawAsync(
        HttpClient client, string token, Guid memberId, decimal amount, string method = "Cash", string reason = "درخواست عضو",
        Guid? requestId = null) =>
            SendAsync(client, token, HttpMethod.Post, $"/api/members/{memberId}/wallet/withdrawals",
                new { amount, method, reason, requestId = requestId ?? Guid.CreateVersion7() });

    private static async Task<PagedResponse<WalletMovementResponse>> MovementsAsync(
        HttpClient client, string token, Guid memberId, string query = "") =>
            await ReadAsync<PagedResponse<WalletMovementResponse>>(
                await SendAsync(client, token, HttpMethod.Get, $"/api/members/{memberId}/wallet/movements{query}"));

    private static async Task<WalletSettingsResponse> GetSettingsAsync(HttpClient client, string token) =>
        await ReadAsync<WalletSettingsResponse>(await SendAsync(client, token, HttpMethod.Get, SettingsPath));

    private static Task<HttpResponseMessage> UpdateSettingsAsync(HttpClient client, string token, object body) =>
        SendAsync(client, token, HttpMethod.Put, SettingsPath, body);

    private static async Task<HttpStatusCode[]> StatusesAsync(IEnumerable<Task<HttpResponseMessage>> requests)
    {
        var responses = await Task.WhenAll(requests);
        var statuses = responses.Select(response => response.StatusCode).ToArray();
        foreach (var response in responses)
        {
            response.Dispose();
        }

        return statuses;
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
        where T : class
    {
        using (response)
        {
            response.IsSuccessStatusCode.ShouldBeTrue($"answered {(int)response.StatusCode}.");

            return (await response.Content.ReadFromJsonAsync<T>(TestContext.Current.CancellationToken)).ShouldNotBeNull();
        }
    }

    private static async Task<JsonDocument> JsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

    private static async Task<string?> FieldCodeAsync(HttpResponseMessage response, string field)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        using var body = await JsonAsync(response);

        return body.RootElement.GetProperty("errors").GetProperty(field)[0].GetProperty("code").GetString();
    }

    private static Task<HttpResponseMessage> SendAsync(
        HttpClient client, string token, HttpMethod method, string path, object? body = null)
    {
        var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return client.SendAsync(request.WithBearer(token), TestContext.Current.CancellationToken);
    }
}
