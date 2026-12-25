using System.Net;
using System.Text;
using System.Text.Json;

using Gym.Application.Common.Gateway;
using Gym.Infrastructure.OnlinePayments;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Gym.Api.IntegrationTests.OnlinePayments;

/// <summary>
/// What is sent to Zarinpal and how each of its answers is read (ADR 0012, task 17.2). The answers
/// are the ones its guide shows; nothing here reaches the network.
/// </summary>
public sealed class ZarinpalGatewayTests
{
    private const string MerchantId = "11111111-2222-3333-4444-555555555555";
    private const string Authority = "A0000000000000000000000000000wwOGYpd";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // ---- Starting ----

    [Fact]
    public async Task StartAsync_Accepted_GivesTheAuthority()
    {
        var zarinpal = new Stub($$"""{"data":{"code":100,"message":"Success","authority":"{{Authority}}","fee_type":"Merchant","fee":100},"errors":[]}""");

        var started = await Gateway(zarinpal).StartAsync(Request(), Ct);

        started.Authority.ShouldBe(Authority);
        // The gym's own page on its public domain, never Zarinpal's directly (ADR 0012).
        started.PayUrl.ShouldBe($"https://gym.test/pay/#{Authority}");
    }

    [Fact]
    public async Task StartAsync_Request_IsInRialsAndNeverVerifiedByItself()
    {
        var zarinpal = new Stub("""{"data":[],"errors":{"code":-9,"message":"","validations":[]}}""");
        var orderId = Guid.CreateVersion7();

        await Gateway(zarinpal).StartAsync(new GatewayPaymentRequest(orderId, 1_800_000m, "خرید پلن"), Ct);

        var (uri, body) = zarinpal.Requests.ShouldHaveSingleItem();
        uri.ToString().ShouldBe("https://payment.zarinpal.com/pg/v4/payment/request.json");
        body.GetProperty("merchant_id").GetString().ShouldBe(MerchantId);
        body.GetProperty("amount").GetInt64().ShouldBe(18_000_000);
        body.GetProperty("currency").GetString().ShouldBe("IRR");
        body.GetProperty("description").GetString().ShouldBe("خرید پلن");
        body.GetProperty("callback_url").GetString().ShouldBe("https://gym.test/pay/return");
        var metadata = body.GetProperty("metadata");
        metadata.GetProperty("auto_verify").GetBoolean().ShouldBeFalse();
        metadata.GetProperty("order_id").GetString().ShouldBe(orderId.ToString());

        // Who the member is stays with the gym.
        metadata.EnumerateObject().Select(property => property.Name).ShouldBe(["auto_verify", "order_id"]);
    }

    [Theory]
    [InlineData("""{"data":[],"errors":{"code":-10,"message":"Terminal is not valid","validations":[]}}""")]
    [InlineData("""{"data":{"code":100,"message":"Success"},"errors":[]}""")]
    [InlineData("""{"data":{},"errors":{"code":-12,"message":"Too many attempts","validations":[]}}""")]
    [InlineData("<html>502 Bad Gateway</html>")]
    [InlineData("[]")]
    [InlineData("")]
    public async Task StartAsync_RefusedOrUnreadable_StartsNothing(string answer) =>
        (await Gateway(new Stub(answer)).StartAsync(Request(), Ct)).Authority.ShouldBeNull();

    // ---- Asking ----

    [Theory]
    [InlineData("IN_BANK", GatewayPaymentState.InBank)]
    [InlineData("PAID", GatewayPaymentState.Paid)]
    [InlineData("VERIFIED", GatewayPaymentState.Verified)]
    [InlineData("FAILED", GatewayPaymentState.Failed)]
    [InlineData("REVERSED", GatewayPaymentState.Reversed)]
    [InlineData("SOMETHING_NEW", GatewayPaymentState.Unknown)]
    public async Task AskAsync_EachStatus_IsRead(string status, GatewayPaymentState expected)
    {
        var zarinpal = new Stub($$"""{"data":{"status":"{{status}}","code":100,"message":"Success"},"errors":[]}""");

        (await Gateway(zarinpal).AskAsync(Authority, Ct)).ShouldBe(expected);

        var (uri, body) = zarinpal.Requests.ShouldHaveSingleItem();
        uri.AbsolutePath.ShouldBe("/pg/v4/payment/inquiry.json");
        body.GetProperty("authority").GetString().ShouldBe(Authority);
    }

    [Fact]
    public async Task AskAsync_AnAuthorityZarinpalDoesNotKnow_IsUnknownAndNotFailed()
    {
        // The guide's own example, which has no «data» at all.
        var zarinpal = new Stub("""{"message":"Invalid authority","errors":{"authority":["Invalid authority.","-54"]}}""");

        (await Gateway(zarinpal).AskAsync(Authority, Ct)).ShouldBe(GatewayPaymentState.Unknown);
    }

    // ---- Verifying ----

    [Theory]
    [InlineData(100)]
    [InlineData(101)]
    public async Task VerifyAsync_VerifiedNowOrBefore_GivesTheReferenceAndTheHiddenCard(int code)
    {
        var zarinpal = new Stub(
            $$"""{"data":{"code":{{code}},"message":"Verified","card_hash":"1EBE3EBEBE35C7EC","card_pan":"502229******5995","ref_id":201,"fee_type":"Merchant","fee":0},"errors":[]}""");

        var verification = await Gateway(zarinpal).VerifyAsync(Authority, 1_800_000m, Ct);

        verification.ShouldBe(new GatewayVerification(true, "201", "502229******5995"));
        var (uri, body) = zarinpal.Requests.ShouldHaveSingleItem();
        uri.AbsolutePath.ShouldBe("/pg/v4/payment/verify.json");
        body.GetProperty("amount").GetInt64().ShouldBe(18_000_000);
        body.GetProperty("authority").GetString().ShouldBe(Authority);
    }

    [Fact]
    public async Task VerifyAsync_VerifiedWithNothingElseUsable_IsStillVerified()
    {
        // The money is the gym's whatever the rest of the answer looks like.
        var zarinpal = new Stub($$"""{"data":{"code":100,"card_pan":"{{new string('5', 40)}}"},"errors":[]}""");

        (await Gateway(zarinpal).VerifyAsync(Authority, 1_800_000m, Ct)).ShouldBe(new GatewayVerification(true));
    }

    [Theory]
    [InlineData("""{"data":[],"errors":{"code":-50,"message":"amounts values is not the same","validations":[]}}""")]
    [InlineData("""{"data":{},"errors":{"code":-51,"message":"session is not active paid try","validations":[]}}""")]
    [InlineData("not json")]
    public async Task VerifyAsync_RefusedOrUnreadable_IsNotVerified(string answer) =>
        (await Gateway(new Stub(answer)).VerifyAsync(Authority, 1_800_000m, Ct)).ShouldBe(GatewayVerification.NotVerified);

    // ---- No answer at all ----

    [Fact]
    public async Task EachRequest_WhenTheNetworkFailsOrTimesOut_IsNotKnownAndDoesNotThrow()
    {
        foreach (var failure in new Exception[] { new HttpRequestException("no route"), new TaskCanceledException("timeout") })
        {
            var gateway = Gateway(new Stub(failure));

            (await gateway.StartAsync(Request(), Ct)).ShouldBe(GatewayStart.NotStarted);
            (await gateway.AskAsync(Authority, Ct)).ShouldBe(GatewayPaymentState.Unknown);
            (await gateway.VerifyAsync(Authority, 1_800_000m, Ct)).ShouldBe(GatewayVerification.NotVerified);
        }
    }

    private static GatewayPaymentRequest Request() => new(Guid.CreateVersion7(), 1_800_000m, "خرید پلن");

    private static ZarinpalGateway Gateway(Stub stub)
    {
        var options = new OnlinePaymentOptions { PayUrl = "https://gym.test/pay/", ReturnUrl = "https://gym.test/pay/return" };
        options.Zarinpal.MerchantId = MerchantId;

        return new ZarinpalGateway(
            new HttpClient(stub) { BaseAddress = ZarinpalGateway.RealAddress },
            Options.Create(options),
            NullLogger<ZarinpalGateway>.Instance);
    }

    /// <summary>Stands where Zarinpal would be, as <c>StubKavenegar</c> does for the SMS.</summary>
    private sealed class Stub : HttpMessageHandler
    {
        private readonly string _answer = string.Empty;
        private readonly Exception? _failure;

        public Stub(string answer) => _answer = answer;

        public Stub(Exception failure) => _failure = failure;

        public List<(Uri Uri, JsonElement Body)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (_failure is not null)
            {
                throw _failure;
            }

            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
            Requests.Add((request.RequestUri!, body.RootElement.Clone()));

            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(_answer, Encoding.UTF8, "application/json") };
        }
    }
}
