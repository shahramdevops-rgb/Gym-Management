using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Api.IntegrationTests.SiteAuth;
using Gym.Application.Common;
using Gym.Application.Common.Gateway;
using Gym.Application.Notifications.SendSubscriptionReceipt;
using Gym.Application.Notifications.SendWelcome;
using Gym.Application.OnlinePayments;
using Gym.Application.OnlinePayments.SettleOnlinePayments;
using Gym.Application.Subscriptions;
using Gym.Domain.Payments;
using Gym.Infrastructure.Jobs;

using Hangfire;
using Hangfire.Storage;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace Gym.Api.IntegrationTests.OnlinePayments;

/// <summary>
/// The background job that settles the payments nobody came back from (BUSINESS_RULES.md §17, task
/// 17.2). It is made here as Hangfire would make it, on a clock a while after the purchase started;
/// the test host's own Hangfire leaves a purchase of its first two minutes alone.
/// </summary>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class SettleOnlinePaymentsTests(DatabaseFixture fixture) : OnlinePaymentTestBase(fixture)
{
    [Fact]
    public async Task Run_PaidByAMemberWhoNeverCameBack_WritesThePlan()
    {
        var (_, client, token) = await BuyerAsync();
        var (id, authority) = await StartOkAsync(client, token);
        Bank.Tell(authority, GatewayPaymentState.Paid);

        await RunAsync(after: TimeSpan.FromMinutes(3));

        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Paid);
        (await PlansAsync()).ShouldHaveSingleItem();
        (await PaymentsAsync()).ShouldHaveSingleItem().ReceivedByUserId.ShouldBeNull();
    }

    [Fact]
    public async Task Run_AWalletChargedByAMemberWhoNeverCameBack_IsOnTheWalletOnce()
    {
        var (member, client, token) = await BuyerAsync();
        await TestWallets.ConfigureAsync(Fixture, isOnlineEnabled: true);
        using var started = await SendAsync(client, token, HttpMethod.Post, "/api/site/me/wallet/charges", new { amount = 500_000m });
        var id = (await started.ReadJsonAsync()).GetProperty("id").GetGuid();
        Bank.Tell((await RowAsync(id)).Authority.ShouldNotBeNull(), GatewayPaymentState.Paid);

        await Task.WhenAll(RunAsync(TimeSpan.FromMinutes(3)), RunAsync(TimeSpan.FromMinutes(3)));
        await RunAsync(TimeSpan.FromMinutes(5));

        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Paid);
        var charge = (await PaymentsAsync()).ShouldHaveSingleItem();
        charge.WalletMemberId.ShouldBe(member.Id);
        charge.Amount.ShouldBe(500_000m);
        (await PlansAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Run_AgainAndBesideTheReturn_WritesOnePlan()
    {
        var (_, client, token) = await BuyerAsync();
        var (_, authority) = await StartOkAsync(client, token);
        Bank.Tell(authority, GatewayPaymentState.Paid);

        await Task.WhenAll(RunAsync(TimeSpan.FromMinutes(3)), ReturnAsync(client, authority), RunAsync(TimeSpan.FromMinutes(3)));
        await RunAsync(TimeSpan.FromMinutes(5));

        (await PlansAsync()).ShouldHaveSingleItem();
        (await PaymentsAsync()).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Run_InTheFirstTwoMinutes_LeavesTheMemberAlone()
    {
        var (_, client, token) = await BuyerAsync();
        var (id, _) = await StartOkAsync(client, token);
        var gateway = new ScriptedPaymentGateway();

        await RunAsync(TimeSpan.FromMinutes(1), gateway);

        gateway.Asked.ShouldBeEmpty();
        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Open);
    }

    [Fact]
    public async Task Run_NeverFinishedAtTheBank_FailsAfterADay()
    {
        var (_, client, token) = await BuyerAsync();
        var (id, _) = await StartOkAsync(client, token);

        await RunAsync(TimeSpan.FromHours(23));
        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Open);

        await RunAsync(TimeSpan.FromHours(25));
        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Failed);
    }

    [Fact]
    public async Task Run_WhenTheGatewayDoesNotAnswer_KeepsAskingForAWeek()
    {
        var (_, client, token) = await BuyerAsync();
        var (id, _) = await StartOkAsync(client, token);
        var silent = new ScriptedPaymentGateway { OnAsk = _ => GatewayPaymentState.Unknown };

        await RunAsync(TimeSpan.FromDays(6), silent);
        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Open);

        await RunAsync(TimeSpan.FromDays(8), silent);
        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Failed);
    }

    [Fact]
    public async Task Run_PaidButTheVerificationGotNoAnswer_IsWrittenByALaterRun()
    {
        var (_, client, token) = await BuyerAsync();
        var (id, authority) = await StartOkAsync(client, token);
        Bank.Tell(authority, GatewayPaymentState.Paid);

        await RunAsync(TimeSpan.FromMinutes(3), new ScriptedPaymentGateway { OnAsk = _ => GatewayPaymentState.Paid });
        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Open);
        (await PlansAsync()).ShouldBeEmpty();

        await RunAsync(TimeSpan.FromMinutes(5));
        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Paid);
        (await PlansAsync()).ShouldHaveSingleItem();
    }

    // ---- Money the gym said yes to is never lost sight of ----

    [Fact]
    public async Task Run_VerifiedMoneyTheGatewayDoesNotConfirmAgain_StaysOpenHoweverOld()
    {
        // The app stopped before saving, and has not been able to finish since.
        var (_, client, token) = await BuyerAsync();
        var (id, authority) = await StartOkAsync(client, token);
        var halfSilent = new ScriptedPaymentGateway { OnAsk = _ => GatewayPaymentState.Verified };

        await RunAsync(TimeSpan.FromHours(25), halfSilent);
        await RunAsync(TimeSpan.FromDays(8), halfSilent);
        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Open);

        Bank.Tell(authority, GatewayPaymentState.Verified);
        await RunAsync(TimeSpan.FromDays(9));
        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Paid);
        (await PlansAsync()).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Run_ASecondTryWhoseVerificationWasNotHeard_IsStillFoundAfterTheHour()
    {
        var (_, client, token) = await BuyerAsync();
        var (id, authority) = await StartOkAsync(client, token);
        Bank.Tell(authority, GatewayPaymentState.Failed);
        await ReturnAsync(client, authority, status: "NOK");

        // Paid on the second try and accepted; the verification reached the gateway, its answer not us.
        await RunAsync(TimeSpan.FromMinutes(30), new ScriptedPaymentGateway { OnAsk = _ => GatewayPaymentState.Paid });
        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Open);

        Bank.Tell(authority, GatewayPaymentState.Verified);
        await RunAsync(TimeSpan.FromHours(3));

        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Paid);
        (await PlansAsync()).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Run_TheMemberDeactivatedAfterTheGymSaidYes_IsStillRecorded()
    {
        var (member, client, token) = await BuyerAsync();
        var (id, authority) = await StartOkAsync(client, token);
        await RunAsync(TimeSpan.FromMinutes(3), new ScriptedPaymentGateway { OnAsk = _ => GatewayPaymentState.Paid });
        await DeactivateAsync(member.Id);
        Bank.Tell(authority, GatewayPaymentState.Paid);

        await RunAsync(TimeSpan.FromMinutes(5));

        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Paid);
        (await PlansAsync()).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Run_AnAnswerOlderThanTheGymsYes_DoesNotCloseIt()
    {
        // «Failed» was heard before the second try; another request accepted that try meanwhile.
        var (_, client, token) = await BuyerAsync();
        var (id, _) = await StartOkAsync(client, token);
        var gateway = new ScriptedPaymentGateway
        {
            OnAsk = _ =>
            {
                ExecuteAsync("UPDATE online_payments SET accepted_at = now()").GetAwaiter().GetResult();

                return GatewayPaymentState.Failed;
            },
        };

        await RunAsync(TimeSpan.FromMinutes(3), gateway);

        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Open);
    }

    [Fact]
    public async Task Run_AcceptedButNeverVerified_IsGivenUpAfterAWeek()
    {
        var (_, client, token) = await BuyerAsync();
        var (id, _) = await StartOkAsync(client, token);
        var refusing = new ScriptedPaymentGateway { OnAsk = _ => GatewayPaymentState.Paid };

        await RunAsync(TimeSpan.FromMinutes(3), refusing);
        await RunAsync(TimeSpan.FromDays(6), refusing);
        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Open);

        await RunAsync(TimeSpan.FromDays(8), refusing);
        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Failed);
    }

    // ---- Which ones are asked about, and for how long ----

    [Fact]
    public async Task Run_EachPace_LeavesTheOtherOnesPayments()
    {
        var (_, client, token) = await BuyerAsync();
        await StartOkAsync(client, token);
        var gateway = new ScriptedPaymentGateway { OnAsk = _ => GatewayPaymentState.InBank };

        await RunAsync(TimeSpan.FromMinutes(30), gateway, older: true);
        await RunAsync(TimeSpan.FromMinutes(90), gateway, older: false);
        gateway.Asked.ShouldBeEmpty();

        await RunAsync(TimeSpan.FromMinutes(30), gateway, older: false);
        await RunAsync(TimeSpan.FromMinutes(90), gateway, older: true);
        gateway.Asked.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Run_WhenTheGatewayHangs_EndsBeforeTheNextRunStarts()
    {
        var (_, client, token) = await BuyerAsync();
        for (var i = 0; i < 6; i++)
        {
            await StartOkAsync(client, token);
        }

        var time = new FakeTimeProvider(DateTimeOffset.UtcNow.AddMinutes(3));
        var hanging = new ScriptedPaymentGateway
        {
            OnAsk = _ =>
            {
                time.Advance(TimeSpan.FromSeconds(15));

                return GatewayPaymentState.Unknown;
            },
        };

        await RunAsync(time, hanging, older: false);

        hanging.Asked.Count.ShouldBe(3);
    }

    [Fact]
    public async Task Run_WhenTheGatewayIsSlow_AsksAboutAcceptedMoneyFirst()
    {
        var (_, client, token) = await BuyerAsync();
        var accepted = await StartOkAsync(client, token);
        for (var i = 0; i < 4; i++)
        {
            await StartOkAsync(client, token);
        }

        // Last, because no purchase starts beside one being verified (§17).
        await AcceptedAndUnheardAsync(accepted.Id);

        var time = new FakeTimeProvider(DateTimeOffset.UtcNow.AddHours(20));
        var slow = new ScriptedPaymentGateway
        {
            OnAsk = _ =>
            {
                time.Advance(TimeSpan.FromSeconds(15));

                return GatewayPaymentState.InBank;
            },
        };

        await RunAsync(time, slow, older: true);

        slow.Asked.Count.ShouldBe(3);
        slow.Asked[0].ShouldBe(accepted.Authority);
    }

    [Fact]
    public void Schedule_AtStartup_AsksTheNewOnesEveryTwoMinutesAndTheOlderEveryQuarter()
    {
        using var connection = Fixture.Services.GetRequiredService<JobStorage>().GetConnection();
        var jobs = connection.GetRecurringJobs();

        var forNew = jobs.Single(job => job.Id == RecurringJobScheduler.OnlinePaymentsJobId);
        var forOlder = jobs.Single(job => job.Id == RecurringJobScheduler.OlderOnlinePaymentsJobId);

        forNew.Cron.ShouldBe("*/2 * * * *");
        forNew.Job.Method.Name.ShouldBe(nameof(OnlinePaymentsJob.RunNew));
        forOlder.Cron.ShouldBe("7,23,37,53 * * * *");
        forOlder.Job.Method.Name.ShouldBe(nameof(OnlinePaymentsJob.RunOlder));
    }

    [Fact]
    public async Task Run_AFailedOnePaidOnASecondTry_IsStillFoundWithinTheHour()
    {
        var (_, client, token) = await BuyerAsync();
        var (id, authority) = await StartOkAsync(client, token);
        Bank.Tell(authority, GatewayPaymentState.Failed);
        await ReturnAsync(client, authority, status: "NOK");
        Bank.Tell(authority, GatewayPaymentState.Paid);

        await RunAsync(TimeSpan.FromMinutes(30));

        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Paid);
    }

    [Fact]
    public async Task Run_AnOldFailedOneAndASettledOne_AreNotAskedAbout()
    {
        var (_, client, token) = await BuyerAsync();
        var failed = await StartOkAsync(client, token);
        Bank.Tell(failed.Authority, GatewayPaymentState.Failed);
        await ReturnAsync(client, failed.Authority, status: "NOK");
        var paid = await StartOkAsync(client, token);
        Bank.Tell(paid.Authority, GatewayPaymentState.Paid);
        await ReturnAsync(client, paid.Authority);
        var gateway = new ScriptedPaymentGateway();

        await RunAsync(TimeSpan.FromHours(2), gateway);

        gateway.Asked.ShouldBeEmpty();
    }

    [Fact]
    public async Task Run_OneThatNeverReachedTheGateway_FailsWithoutAQuestion()
    {
        var (member, _, _) = await BuyerAsync();
        var id = Guid.CreateVersion7();
        await ExecuteAsync(
            $"""
            INSERT INTO online_payments (id, member_id, purpose, session_count, session_price, amount, status, started_at, created_at)
            VALUES ('{id}', '{member.Id}', 'Plan', 12, 150000, 1800000, 'Open', now(), now())
            """);
        var gateway = new ScriptedPaymentGateway();

        await RunAsync(TimeSpan.FromMinutes(3), gateway);

        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Failed);
        gateway.Asked.ShouldBeEmpty();
    }

    [Fact]
    public async Task Run_WhenOneCannotBeSettled_StillSettlesTheOthers()
    {
        var (_, client, token) = await BuyerAsync();
        var older = await StartOkAsync(client, token);
        var newer = await StartOkAsync(client, token);
        var gateway = new ScriptedPaymentGateway
        {
            OnAsk = authority => authority == newer.Authority
                ? throw new InvalidOperationException("broken")
                : GatewayPaymentState.Failed,
        };

        await RunAsync(TimeSpan.FromMinutes(3), gateway);

        gateway.Asked.ShouldBe([newer.Authority, older.Authority], "the newest first.");
        (await RowAsync(newer.Id)).Status.ShouldBe(OnlinePaymentStatus.Open);
        (await RowAsync(older.Id)).Status.ShouldBe(OnlinePaymentStatus.Failed);
    }

    /// <summary>One run of the job, <paramref name="after"/> now: the pace that looks at payments of that age.</summary>
    private Task RunAsync(TimeSpan after, IPaymentGateway? gateway = null, bool? older = null) =>
        RunAsync(new FakeTimeProvider(DateTimeOffset.UtcNow + after), gateway, older ?? after > SettleOnlinePaymentsHandler.NewFor);

    private async Task RunAsync(FakeTimeProvider time, IPaymentGateway? gateway, bool older)
    {
        await using var scope = Fixture.CreateScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<IAppDbContext>();

        var settler = new OnlinePaymentSettler(
            db,
            gateway ?? Bank,
            services.GetRequiredService<IGymCalendar>(),
            time,
            services.GetRequiredService<SubscriptionSeller>(),
            services.GetRequiredService<SubscriptionReceipts>(),
            services.GetRequiredService<Welcomes>(),
            NullLogger<OnlinePaymentSettler>.Instance);

        await new SettleOnlinePaymentsHandler(db, settler, time, NullLogger<SettleOnlinePaymentsHandler>.Instance).Handle(older, Ct);
    }
}
