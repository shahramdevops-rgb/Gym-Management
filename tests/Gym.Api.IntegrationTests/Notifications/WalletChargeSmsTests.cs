using System.Net;
using System.Net.Http.Json;

using Gym.Api.IntegrationTests.Auth;
using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Application.Common;
using Gym.Application.Common.Sms;
using Gym.Application.Notifications;
using Gym.Application.Notifications.SendWalletChargeSms;
using Gym.Application.Subscriptions;
using Gym.Domain.Members;
using Gym.Domain.Notifications;
using Gym.Infrastructure.Calendar;
using Gym.Infrastructure.Identity;
using Gym.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using Npgsql;

namespace Gym.Api.IntegrationTests.Notifications;

/// <summary>
/// The member's SMS when their wallet is charged at the desk (BUSINESS_RULES.md §18 <i>The SMS for a charge</i>,
/// task 18.3). The charges go through the API, so they ask the test host's recording scheduler for the
/// message; the job is then made as Hangfire would make it, on a clock pinned to the hour each test
/// needs.
/// </summary>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class WalletChargeSmsTests(DatabaseFixture fixture) : DatabaseTestBase(fixture)
{
    private static readonly TimeZoneInfo Tehran = TimeZoneInfo.FindSystemTimeZoneById("Asia/Tehran");

    private static readonly SmsRetrySchedule NoWait = new(3, [TimeSpan.Zero, TimeSpan.Zero]);

    private static int _phoneSuffix;

    // ---- Asked for by the charge ----

    [Fact]
    public async Task Charge_AtTheDesk_AsksForItsSms()
    {
        await TurnOnAsync();
        var (client, token) = await OwnerClientAsync();
        var member = await AddMemberAsync();
        var scheduler = Scheduler();

        var charge = await TestWallets.ChargeOkAsync(client, token, member.Id, 500_000m);

        scheduler.Asked.ShouldHaveSingleItem().SubscriptionId.ShouldBe(charge.PaymentId);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Charge_ThisKindOrAllSmsOff_AsksForNothing(bool allSms, bool walletCharge)
    {
        await TurnOnAsync(allSms, walletCharge);
        var (client, token) = await OwnerClientAsync();
        var member = await AddMemberAsync();
        var scheduler = Scheduler();

        await TestWallets.ChargeOkAsync(client, token, member.Id, 500_000m);

        scheduler.Asked.ShouldBeEmpty();
    }

    [Fact]
    public async Task Charge_Refused_AsksForNothing()
    {
        await TurnOnAsync();
        var (client, token) = await OwnerClientAsync();
        await TestWallets.ConfigureAsync(Fixture, maxCharge: 1_000_000m);
        var member = await AddMemberAsync();
        var scheduler = Scheduler();

        using var response = await TestWallets.ChargeAsync(client, token, member.Id, 1_000_001m);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        scheduler.Asked.ShouldBeEmpty();
    }

    /// <summary>Only a charge has one: the Owner giving money back and a plan paid from it have none (§18).</summary>
    [Fact]
    public async Task WithdrawAndSpend_AskForNothingOfTheWallets()
    {
        await TurnOnAsync(receipt: true);
        var (client, token) = await OwnerClientAsync();
        var member = await AddMemberAsync();
        await TestWallets.ChargeOkAsync(client, token, member.Id, 1_500_000m);
        var plan = await AssignOkAsync(client, token, member.Id, leaveWallet: true);
        var scheduler = Scheduler();

        await PostOkAsync(client, token, $"/api/members/{member.Id}/wallet/withdrawals", new { amount = 100_000m, method = "Cash", reason = "به درخواست عضو", requestId = Guid.CreateVersion7() });
        await PostOkAsync(client, token, $"/api/subscriptions/{plan.Id}/payments", new { amount = 900_000m, method = "Wallet" });

        scheduler.Asked.ShouldBeEmpty();
    }

    /// <summary>§18: a plan paid from the wallet earns the receipt SMS like any other (§10).</summary>
    [Fact]
    public async Task Pay_PlanInFullFromTheWallet_AsksForItsReceipt()
    {
        await TurnOnAsync(receipt: true);
        var (client, token) = await OwnerClientAsync();
        var member = await AddMemberAsync();
        await TestWallets.ChargeOkAsync(client, token, member.Id, 1_500_000m);
        var plan = await AssignOkAsync(client, token, member.Id, leaveWallet: true);
        var receipts = Fixture.Services.GetRequiredService<ISubscriptionReceiptScheduler>()
            .ShouldBeOfType<RecordingSubscriptionReceiptScheduler>();
        receipts.Clear();

        await PostOkAsync(client, token, $"/api/subscriptions/{plan.Id}/payments", new { amount = 900_000m, method = "Wallet" });

        receipts.Asked.ShouldHaveSingleItem().SubscriptionId.ShouldBe(plan.Id);
    }

    [Theory]
    [InlineData(22, 30, 1)]
    [InlineData(6, 0, 0)]
    public async Task Queue_OutsideTheHours_IsPutOffToTenInTheMorning(int hour, int minute, int daysLater)
    {
        await TurnOnAsync();
        var day = new DateOnly(2026, 12, 24);
        var scheduler = Scheduler();
        var paymentId = Guid.CreateVersion7();

        await using var scope = Fixture.CreateScope();
        await Sms(scope, At(day, hour, minute)).QueueAsync(paymentId, TestContext.Current.CancellationToken);

        scheduler.Asked.ShouldHaveSingleItem()
            .ShouldBe((paymentId, (DateTimeOffset?)At(day.AddDays(daysLater), 10, 0)));
    }

    [Fact]
    public async Task Queue_WithinTheHours_IsSentAtOnce()
    {
        await TurnOnAsync();
        var scheduler = Scheduler();

        await using var scope = Fixture.CreateScope();
        await Sms(scope, At(new DateOnly(2026, 12, 24), 21, 59)).QueueAsync(Guid.CreateVersion7(), TestContext.Current.CancellationToken);

        scheduler.Asked.ShouldHaveSingleItem().At.ShouldBeNull();
    }

    /// <summary>The money is already saved: a job runner that cannot take the message loses the SMS, not the charge.</summary>
    [Fact]
    public async Task Queue_JobRunnerFails_DoesNotFailTheCharge()
    {
        await TurnOnAsync();
        var (_, calendar) = Clock(At(Today(), 12, 0));

        await using var scope = Fixture.CreateScope();
        var sms = new WalletChargeSms(
            scope.ServiceProvider.GetRequiredService<IAppDbContext>(), calendar, new BrokenScheduler(), NullLogger<WalletChargeSms>.Instance);

        await Should.NotThrowAsync(() => sms.QueueAsync(Guid.CreateVersion7(), TestContext.Current.CancellationToken));
    }

    // ---- The job ----

    [Fact]
    public async Task Handle_Charge_SendsTheAmountAndTheBalanceToTheMember()
    {
        await TurnOnAsync();
        var (client, token) = await OwnerClientAsync();
        var member = await AddMemberAsync("سید علی رضایی");
        await TestWallets.ChargeOkAsync(client, token, member.Id, 300_000m);
        var charge = await TestWallets.ChargeOkAsync(client, token, member.Id, 500_000m, "Card");
        var sender = new ScriptedSmsSender();

        var outcome = await HandleAsync(charge.PaymentId, sender, At(Today(), 12, 0));

        outcome.ShouldBe(WalletChargeSmsOutcome.Sent);
        var message = (await NotificationsAsync()).ShouldHaveSingleItem();
        message.Kind.ShouldBe(NotificationKind.WalletCharge);
        message.MemberId.ShouldBe(member.Id);
        message.PaymentId.ShouldBe(charge.PaymentId);
        message.Recipient.ShouldBe(member.PhoneNumber);
        message.Status.ShouldBe(NotificationStatus.Sent);
        message.Text.ShouldBe(
            "علی عزیز، کیف پول شما در باشگاه پاسارگاد ۵۰۰٬۰۰۰ تومان شارژ شد. موجودی پس از شارژ: ۸۰۰٬۰۰۰ تومان. سپاس!\nلغو11");
        sender.Requests.ShouldHaveSingleItem().Receptor.ShouldBe(member.PhoneNumber);
    }

    /// <summary>A charge at 23:00 is told at 10:00: what moved the wallet since is not in the text.</summary>
    [Fact]
    public async Task Handle_WalletMovedSinceTheCharge_StillTellsTheBalanceRightAfterIt()
    {
        await TurnOnAsync();
        var (client, token) = await OwnerClientAsync();
        var member = await AddMemberAsync("مریم کاظمی");
        var charge = await TestWallets.ChargeOkAsync(client, token, member.Id, 1_000_000m);
        // The plan comes off the wallet by itself (§18).
        await AssignOkAsync(client, token, member.Id);
        await TestWallets.ChargeOkAsync(client, token, member.Id, 200_000m);

        await HandleAsync(charge.PaymentId, new ScriptedSmsSender(), At(Today(), 12, 0));

        (await NotificationsAsync()).ShouldHaveSingleItem().Text
            .ShouldBe(SmsText.ForWalletCharge(member.FullName, 1_000_000m, settledDebt: 0m, 1_000_000m));
    }

    [Fact]
    public async Task Handle_ChargeThatPaidADebt_SaysHowMuchWentThereAndWhatIsLeft()
    {
        await TurnOnAsync();
        var (client, token) = await OwnerClientAsync();
        var member = await AddMemberAsync("مریم کاظمی");
        var plan = await AssignOkAsync(client, token, member.Id);
        var charge = await TestWallets.ChargeOkAsync(client, token, member.Id, 1_500_000m);

        await HandleAsync(charge.PaymentId, new ScriptedSmsSender(), At(Today(), 12, 0));

        (await NotificationsAsync()).ShouldHaveSingleItem().Text
            .ShouldBe(SmsText.ForWalletCharge(member.FullName, 1_500_000m, plan.Price, 1_500_000m - plan.Price));
    }

    [Fact]
    public async Task Handle_TurnedOffSinceTheCharge_SendsNothing()
    {
        await TurnOnAsync();
        var (_, paymentId) = await ChargedAsync();
        await TurnOnAsync(walletCharge: false);
        var sender = new ScriptedSmsSender();

        var outcome = await HandleAsync(paymentId, sender, At(Today(), 12, 0));

        outcome.ShouldBe(WalletChargeSmsOutcome.Off);
        sender.Requests.ShouldBeEmpty();
        (await NotificationsAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Handle_MemberDeactivatedSinceTheCharge_SendsNothing()
    {
        await TurnOnAsync();
        var (member, paymentId) = await ChargedAsync();
        await ExecuteAsync($"UPDATE members SET is_active = false WHERE id = '{member.Id}'");
        var sender = new ScriptedSmsSender();

        var outcome = await HandleAsync(paymentId, sender, At(Today(), 12, 0));

        outcome.ShouldBe(WalletChargeSmsOutcome.NoLongerDue);
        sender.Requests.ShouldBeEmpty();
        (await NotificationsAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task Handle_MadeTwice_SendsOne()
    {
        await TurnOnAsync();
        var (_, paymentId) = await ChargedAsync();
        var sender = new ScriptedSmsSender();

        await HandleAsync(paymentId, sender, At(Today(), 12, 0));
        var second = await HandleAsync(paymentId, sender, At(Today(), 12, 5));

        second.ShouldBe(WalletChargeSmsOutcome.AlreadyWritten);
        sender.Requests.Count.ShouldBe(1);
        (await NotificationsAsync()).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Handle_TwoChargesOfOneMember_SendsOneForEach()
    {
        await TurnOnAsync();
        var (client, token) = await OwnerClientAsync();
        var member = await AddMemberAsync();
        var first = await TestWallets.ChargeOkAsync(client, token, member.Id, 100_000m);
        var second = await TestWallets.ChargeOkAsync(client, token, member.Id, 200_000m);
        var sender = new ScriptedSmsSender();

        (await HandleAsync(first.PaymentId, sender, At(Today(), 12, 0))).ShouldBe(WalletChargeSmsOutcome.Sent);
        (await HandleAsync(second.PaymentId, sender, At(Today(), 12, 1))).ShouldBe(WalletChargeSmsOutcome.Sent);

        sender.Requests.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Handle_RowLeftPendingByAStoppedJob_MarksItUnknownAndSendsNothing()
    {
        await TurnOnAsync();
        var (member, paymentId) = await ChargedAsync();
        await SaveAsync(Notification.ForWalletCharge(member.Id, paymentId, member.PhoneNumber, "متن"));
        var sender = new ScriptedSmsSender();

        var outcome = await HandleAsync(paymentId, sender, At(Today(), 12, 0));

        outcome.ShouldBe(WalletChargeSmsOutcome.Interrupted);
        sender.Requests.ShouldBeEmpty();
        (await NotificationsAsync()).ShouldHaveSingleItem().Status.ShouldBe(NotificationStatus.Unknown);
    }

    [Fact]
    public async Task Handle_TimeComesAt2230_IsPutOffToTenAndSendsNothing()
    {
        await TurnOnAsync();
        var (_, paymentId) = await ChargedAsync();
        var scheduler = Scheduler();
        var sender = new ScriptedSmsSender();

        var outcome = await HandleAsync(paymentId, sender, At(Today(), 22, 30));

        outcome.ShouldBe(WalletChargeSmsOutcome.Deferred);
        sender.Requests.ShouldBeEmpty();
        (await NotificationsAsync()).ShouldBeEmpty();
        scheduler.Asked.ShouldHaveSingleItem().ShouldBe((paymentId, (DateTimeOffset?)At(Today().AddDays(1), 10, 0)));
    }

    [Fact]
    public async Task Handle_FailureThatMayPass_IsTriedAgainAndSent()
    {
        await TurnOnAsync();
        var (_, paymentId) = await ChargedAsync();
        var sender = new ScriptedSmsSender(new SmsSendResult(SmsSendOutcome.RetryableFailure, ErrorCode: 409));

        var outcome = await HandleAsync(paymentId, sender, At(Today(), 12, 0));

        outcome.ShouldBe(WalletChargeSmsOutcome.Sent);
        (await NotificationsAsync()).ShouldHaveSingleItem().Attempts.ShouldBe(2);
    }

    [Fact]
    public async Task Handle_RetryWouldFallAfter2200_IsFailedAfterOneTry()
    {
        await TurnOnAsync();
        var (_, paymentId) = await ChargedAsync();
        var sender = new ScriptedSmsSender(new SmsSendResult(SmsSendOutcome.RetryableFailure, ErrorCode: 409));
        var oneMinute = new SmsRetrySchedule(3, [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5)]);

        var outcome = await HandleAsync(paymentId, sender, At(Today(), 21, 59, 30), oneMinute);

        outcome.ShouldBe(WalletChargeSmsOutcome.Failed);
        sender.Requests.Count.ShouldBe(1);
        (await NotificationsAsync()).ShouldHaveSingleItem().Status.ShouldBe(NotificationStatus.Failed);
    }

    // ---- The database ----

    [Fact]
    public async Task Save_SecondMessageForOneCharge_IsRejected()
    {
        var (member, paymentId) = await ChargedAsync();
        await SaveAsync(Notification.ForWalletCharge(member.Id, paymentId, member.PhoneNumber, "متن"));

        var exception = await Should.ThrowAsync<UniqueConstraintException>(
            () => SaveAsync(Notification.ForWalletCharge(member.Id, paymentId, member.PhoneNumber, "متن دوم")));

        exception.ConstraintName.ShouldBe(NotificationConstraints.OnePerWalletCharge);
    }

    [Fact]
    public async Task Save_WithoutItsCharge_IsRejected()
    {
        var (member, paymentId) = await ChargedAsync();
        await SaveAsync(Notification.ForWalletCharge(member.Id, paymentId, member.PhoneNumber, "متن"));

        var exception = await Should.ThrowAsync<PostgresException>(() => ExecuteAsync("UPDATE notifications SET payment_id = NULL"));

        exception.ConstraintName.ShouldBe(NotificationConstraints.PaymentOnlyForWalletCharge);
    }

    // ---- Helpers ----

    private sealed class BrokenScheduler : IWalletChargeSmsScheduler
    {
        public void SendNow(Guid paymentId) => throw new InvalidOperationException("The job runner's storage is down.");

        public void SendAt(Guid paymentId, DateTimeOffset at) => throw new InvalidOperationException("The job runner's storage is down.");
    }

    private async Task<WalletChargeSmsOutcome> HandleAsync(
        Guid paymentId, ScriptedSmsSender sender, DateTimeOffset at, SmsRetrySchedule? retries = null)
    {
        var (time, calendar) = Clock(at);

        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
        var handler = new SendWalletChargeSmsHandler(
            db,
            calendar,
            time,
            sender,
            retries ?? NoWait,
            new WalletChargeSms(db, calendar, Scheduler(clear: false), NullLogger<WalletChargeSms>.Instance),
            NullLogger<SendWalletChargeSmsHandler>.Instance);

        return await handler.Handle(paymentId, TestContext.Current.CancellationToken);
    }

    private WalletChargeSms Sms(AsyncServiceScope scope, DateTimeOffset at)
    {
        var (_, calendar) = Clock(at);

        return new WalletChargeSms(
            scope.ServiceProvider.GetRequiredService<IAppDbContext>(),
            calendar,
            Scheduler(clear: false),
            NullLogger<WalletChargeSms>.Instance);
    }

    private static (FakeTimeProvider Time, GymCalendar Calendar) Clock(DateTimeOffset at)
    {
        var time = new FakeTimeProvider(at);

        return (time, new GymCalendar(time, Options.Create(new GymCalendarOptions { TimeZone = "Asia/Tehran" })));
    }

    /// <summary>The test host's scheduler (GymApiFactory), emptied of what earlier tests asked for.</summary>
    private RecordingWalletChargeSmsScheduler Scheduler(bool clear = true)
    {
        var scheduler = Fixture.Services.GetRequiredService<IWalletChargeSmsScheduler>()
            .ShouldBeOfType<RecordingWalletChargeSmsScheduler>();
        if (clear)
        {
            scheduler.Clear();
        }

        return scheduler;
    }

    /// <summary>All SMS and the wallet's on, as the Owner would on the page; the receipt when asked, every other kind off.</summary>
    private async Task TurnOnAsync(bool allSms = true, bool walletCharge = true, bool receipt = false)
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var settings = await db.SmsSettings.SingleAsync(TestContext.Current.CancellationToken);
        settings.Update(
            allSms,
            SmsKindSettings.Off,
            LowSessionsSettings.Off,
            SmsKindSettings.Off,
            SmsKindSettings.Off,
            ownerPhone: null,
            dailyReportEnabled: false,
            dailyReportPhone: null,
            dailyReportSendTime: SmsSettings.DefaultDailyReportSendTime,
            subscriptionReceiptEnabled: receipt,
            welcomeEnabled: false,
            welcomeBackEnabled: false,
            debtReminder: SmsKindSettings.Off,
            debtReminderMinAmount: null,
            absence: SmsKindSettings.Off,
            broadcastEnabled: false,
            trainerRequestEnabled: false,
            sessionCancelledEnabled: false,
            coachingPeriodEnding: SmsSettings.CoachingPeriodEndingAtStart,
            coachingWelcomeEnabled: false,
            renewalWelcomeEnabled: false,
            scheduleRequestEnabled: false,
            topStudentEnabled: false,
            walletChargeEnabled: walletCharge).IsSuccess.ShouldBeTrue();
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>A member whose wallet was charged with 500,000 at the desk.</summary>
    private async Task<(Member Member, Guid PaymentId)> ChargedAsync()
    {
        var (client, token) = await OwnerClientAsync();
        var member = await AddMemberAsync();
        var charge = await TestWallets.ChargeOkAsync(client, token, member.Id, 500_000m);

        return (member, charge.PaymentId);
    }

    /// <summary>The Owner signed in, and the wallet open to charges.</summary>
    private async Task<(HttpClient Client, string Token)> OwnerClientAsync()
    {
        await TestUsers.CreateWithOwnPasswordAsync(Fixture, userName: "owner", role: Roles.Owner);
        await TestWallets.ConfigureAsync(Fixture);
        var client = Fixture.CreateClient();

        return (client, await client.LoginForAccessTokenAsync("owner", TestUsers.Password));
    }

    private DateOnly Today() => Fixture.Services.GetRequiredService<IGymCalendar>().Today();

    private async Task<Member> AddMemberAsync(string fullName = "رضا کریمی")
    {
        var suffix = Interlocked.Increment(ref _phoneSuffix);
        var member = TestMembers.Seed(fullName, $"+98918{suffix:D7}");

        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Members.Add(member);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        return member;
    }

    /// <summary>A plan of 900,000, sold and not paid yet.</summary>
    private async Task<SubscriptionResponse> AssignOkAsync(HttpClient client, string token, Guid memberId, bool leaveWallet = false)
    {
        var plan = await TestPlans.AddAsync(Fixture, price: 900_000m);
        using var response = await PostAsync(client, token, $"/api/members/{memberId}/subscriptions", leaveWallet ? plan.BodyLeavingWallet : plan.Body);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);

        return (await response.Content.ReadFromJsonAsync<SubscriptionResponse>(TestContext.Current.CancellationToken)).ShouldNotBeNull();
    }

    private static async Task PostOkAsync(HttpClient client, string token, string path, object body)
    {
        using var response = await PostAsync(client, token, path, body);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string token, string path, object? body)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body) };

        return client.SendAsync(request.WithBearer(token), TestContext.Current.CancellationToken);
    }

    private async Task SaveAsync(Notification notification)
    {
        await using var scope = Fixture.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Notifications.Add(notification);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var scope = Fixture.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database
            .ExecuteSqlRawAsync(sql, TestContext.Current.CancellationToken);
    }

    private async Task<List<Notification>> NotificationsAsync()
    {
        await using var scope = Fixture.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Notifications
            .AsNoTracking()
            .ToListAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>A moment on <paramref name="day"/> at the given time on Tehran's clock.</summary>
    private static DateTimeOffset At(DateOnly day, int hour, int minute, int second = 0)
    {
        var local = day.ToDateTime(new TimeOnly(hour, minute, second), DateTimeKind.Unspecified);

        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, Tehran), TimeSpan.Zero);
    }
}
