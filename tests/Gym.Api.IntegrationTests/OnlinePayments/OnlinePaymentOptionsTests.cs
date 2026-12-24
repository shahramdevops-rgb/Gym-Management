using Gym.Application.Common.Gateway;
using Gym.Infrastructure.OnlinePayments;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;

namespace Gym.Api.IntegrationTests.OnlinePayments;

/// <summary>
/// The <c>OnlinePayments</c> settings (BUSINESS_RULES.md §17, task 17.2): closed unless opened, and
/// never open in Production with a gateway that takes no money.
/// </summary>
public sealed class OnlinePaymentOptionsTests
{
    private const string MerchantId = "11111111-2222-3333-4444-555555555555";

    [Fact]
    public void Default_IsClosedWithTheFakeGateway()
    {
        Validate("Production", new OnlinePaymentOptions()).ShouldBeTrue();

        new OnlinePaymentOptions().Enabled.ShouldBeFalse();
        new OnlinePaymentOptions().Provider.ShouldBe(PaymentGatewayProviders.Fake);
    }

    [Theory]
    [InlineData("Production", PaymentGatewayProviders.Zarinpal, false, true)]
    [InlineData("Production", PaymentGatewayProviders.Zarinpal, true, false)]
    [InlineData("Production", PaymentGatewayProviders.Fake, false, false)]
    [InlineData("Development", PaymentGatewayProviders.Zarinpal, true, true)]
    [InlineData("Development", PaymentGatewayProviders.Fake, false, true)]
    public void Open_InProduction_NeedsTheRealZarinpal(string environment, string provider, bool sandbox, bool accepted) =>
        Validate(environment, Open(provider, sandbox)).ShouldBe(accepted);

    [Fact]
    public void Closed_InProductionWithTheSandbox_IsAccepted()
    {
        // The code goes to the server before buying opens (roadmap 17.5).
        var options = Open(PaymentGatewayProviders.Zarinpal, sandbox: true);
        options.Enabled = false;

        Validate("Production", options).ShouldBeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-uuid")]
    public void Zarinpal_WithoutItsMerchantId_IsRefused(string merchantId)
    {
        var options = Open(PaymentGatewayProviders.Zarinpal, sandbox: false);
        options.Zarinpal.MerchantId = merchantId;

        Validate("Production", options).ShouldBeFalse();
    }

    [Theory]
    [InlineData("", "https://app.test/purchases")]
    [InlineData("https://gym.test/pay/return", "")]
    [InlineData("/pay/return", "https://app.test/purchases")]
    [InlineData("https://gym.test/pay/return", "javascript:alert(1)")]
    public void Open_WithoutItsTwoAddresses_IsRefused(string returnUrl, string resultUrl)
    {
        var options = Open(PaymentGatewayProviders.Fake, sandbox: false);
        options.ReturnUrl = returnUrl;
        options.ResultUrl = resultUrl;

        Validate("Development", options).ShouldBeFalse();
    }

    [Theory]
    [InlineData(PaymentGatewayProviders.Zarinpal, "", false)]
    [InlineData(PaymentGatewayProviders.Zarinpal, "/pay/", false)]
    [InlineData(PaymentGatewayProviders.Fake, "", true)]
    public void Open_WithoutThePayPage_IsRefusedForZarinpalOnly(string provider, string payUrl, bool accepted)
    {
        var options = Open(provider, sandbox: false);
        options.PayUrl = payUrl;

        Validate("Development", options).ShouldBe(accepted);
    }

    [Fact]
    public void UnknownProvider_IsRefused() =>
        Validate("Development", new OnlinePaymentOptions { Provider = "Mellat" }).ShouldBeFalse();

    [Theory]
    [InlineData(PaymentGatewayProviders.Fake, typeof(FakePaymentGateway))]
    [InlineData(PaymentGatewayProviders.Zarinpal, typeof(ZarinpalGateway))]
    public void Provider_ChoosesTheGateway(string provider, Type gateway)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IHostEnvironment>(new HostingEnvironment { EnvironmentName = "Development" });
        services.AddOnlinePayments(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["OnlinePayments:Provider"] = provider,
                ["OnlinePayments:PayUrl"] = "https://gym.test/pay/",
                ["OnlinePayments:ReturnUrl"] = "https://gym.test/pay/return",
                ["OnlinePayments:ResultUrl"] = "https://app.test/purchases",
                ["OnlinePayments:Zarinpal:MerchantId"] = MerchantId,
            })
            .Build());
        using var provided = services.BuildServiceProvider();
        using var scope = provided.CreateScope();

        scope.ServiceProvider.GetRequiredService<IPaymentGateway>().ShouldBeOfType(gateway);
    }

    private static OnlinePaymentOptions Open(string provider, bool sandbox)
    {
        var options = new OnlinePaymentOptions
        {
            Enabled = true,
            Provider = provider,
            PayUrl = "https://gym.test/pay/",
            ReturnUrl = "https://gym.test/pay/return",
            ResultUrl = "https://app.test/purchases",
        };
        options.Zarinpal.MerchantId = MerchantId;
        options.Zarinpal.Sandbox = sandbox;

        return options;
    }

    private static bool Validate(string environment, OnlinePaymentOptions options) =>
        new OnlinePaymentOptionsValidator(new HostingEnvironment { EnvironmentName = environment }).Validate(null, options).Succeeded;
}
