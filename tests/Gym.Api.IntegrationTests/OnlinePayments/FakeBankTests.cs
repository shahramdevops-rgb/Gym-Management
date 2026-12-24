using System.Net;

using Gym.Api.Endpoints;
using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Domain.Payments;
using Gym.Infrastructure.OnlinePayments;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Gym.Api.IntegrationTests.OnlinePayments;

/// <summary>
/// The pretend bank's page (task 17.3): it sells plans for nothing, so above all it is not there in
/// Production.
/// </summary>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class FakeBankTests(DatabaseFixture fixture) : OnlinePaymentTestBase(fixture)
{
    [Theory]
    [InlineData("Production", PaymentGatewayProviders.Fake, false)]
    [InlineData("Production", PaymentGatewayProviders.Zarinpal, false)]
    [InlineData("Development", PaymentGatewayProviders.Zarinpal, false)]
    [InlineData("Development", PaymentGatewayProviders.Fake, true)]
    public async Task Map_InProductionOrBesideTheRealGateway_HasNoPage(string environment, string provider, bool there)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            // The test host's own environment variables open buying for the whole run.
            ["OnlinePayments:Enabled"] = "false",
            ["OnlinePayments:Provider"] = provider,
            ["OnlinePayments:PayUrl"] = "https://gym.test/pay/",
            ["OnlinePayments:ReturnUrl"] = "https://gym.test/pay/return",
            ["OnlinePayments:ResultUrl"] = "https://app.test/purchases",
            ["OnlinePayments:Zarinpal:MerchantId"] = "11111111-2222-3333-4444-555555555555",
        });
        builder.Services.AddRouting();
        builder.Services.AddAuthorization();
        builder.Services.AddOnlinePayments(builder.Configuration);
        await using var app = builder.Build();

        app.MapFakeBankEndpoints();

        ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints).Any().ShouldBe(there);
    }

    [Fact]
    public async Task Pay_FromItsPage_ComesBackAsTheBankDoesAndIsRecorded()
    {
        var (_, client, token) = await BuyerAsync();
        var (id, authority) = await StartOkAsync(client, token);

        using (var page = await client.GetAsync($"{FakePaymentGateway.BankPath}/{authority}", Ct))
        {
            page.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await page.Content.ReadAsStringAsync(Ct)).ShouldContain($"href=\"{FakePaymentGateway.BankPath}/{authority}/pay\"");
        }

        using var paid = await client.GetAsync($"{FakePaymentGateway.BankPath}/{authority}/pay", Ct);
        paid.Headers.Location.ShouldNotBeNull().ToString().ShouldBe($"https://gym.test/pay/return?Authority={authority}&Status=OK");

        await ReturnAsync(client, authority);
        (await RowAsync(id)).Status.ShouldBe(OnlinePaymentStatus.Paid);
    }

    [Fact]
    public async Task Cancel_FromItsPage_ComesBackAsNotPaid()
    {
        var (_, client, token) = await BuyerAsync();
        var (_, authority) = await StartOkAsync(client, token);

        using var cancelled = await client.GetAsync($"{FakePaymentGateway.BankPath}/{authority}/cancel", Ct);

        cancelled.Headers.Location.ShouldNotBeNull().Query.ShouldBe($"?Authority={authority}&Status=NOK");
    }

    [Theory]
    [InlineData("")]
    [InlineData("/pay")]
    [InlineData("/cancel")]
    public async Task AnyPage_OfAPaymentNeverStarted_IsNotFound(string page)
    {
        using var client = Fixture.CreateClient();

        using var response = await client.GetAsync($"{FakePaymentGateway.BankPath}/F0{page}", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
