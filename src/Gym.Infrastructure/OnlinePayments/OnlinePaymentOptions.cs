using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Gym.Infrastructure.OnlinePayments;

/// <summary>The <c>OnlinePayments</c> configuration section (BUSINESS_RULES.md §17, ADR 0012).</summary>
public sealed class OnlinePaymentOptions
{
    public const string SectionName = "OnlinePayments";

    /// <summary>
    /// Whether members may start a purchase. Off when left out: buying opens by a decision (roadmap
    /// 17.5), never by a forgotten setting.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>Which <c>IPaymentGateway</c> is used. <see cref="PaymentGatewayProviders.Fake"/> when left out.</summary>
    public string Provider { get; set; } = PaymentGatewayProviders.Fake;

    /// <summary>
    /// The page on the gym's public domain that sends the member on to Zarinpal (ADR 0012); the
    /// payment's authority is added to it. The fake gateway has a page of its own and does not use it.
    /// </summary>
    public string PayUrl { get; set; } = string.Empty;

    /// <summary>
    /// Where the bank sends the member back to: an address on the domain the gateway is registered
    /// for, the gym's public one (ADR 0012).
    /// </summary>
    public string ReturnUrl { get; set; } = string.Empty;

    /// <summary>The purchase's page in the members' app; the purchase's id is added to it.</summary>
    public string ResultUrl { get; set; } = string.Empty;

    public ZarinpalOptions Zarinpal { get; set; } = new();
}

/// <summary>The <c>OnlinePayments:Zarinpal</c> section.</summary>
public sealed class ZarinpalOptions
{
    /// <summary>
    /// The terminal's code, a UUID. Kept like a secret, out of git: <c>OnlinePayments__Zarinpal__MerchantId</c>
    /// on the server. The sandbox takes any UUID.
    /// </summary>
    public string MerchantId { get; set; } = string.Empty;

    /// <summary>Zarinpal's test environment, where no money moves.</summary>
    public bool Sandbox { get; set; }
}

/// <summary>The values <see cref="OnlinePaymentOptions.Provider"/> accepts.</summary>
public static class PaymentGatewayProviders
{
    /// <summary>No bank at all: what tests use, and what runs until the real one is chosen.</summary>
    public const string Fake = "Fake";

    public const string Zarinpal = "Zarinpal";
}

/// <summary>
/// Refuses to start with a gateway that could not work, and above all with one that would sell the
/// gym's plans for no money: in Production buying opens only with the real Zarinpal.
/// </summary>
public sealed class OnlinePaymentOptionsValidator(IHostEnvironment environment) : IValidateOptions<OnlinePaymentOptions>
{
    public ValidateOptionsResult Validate(string? name, OnlinePaymentOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (options.Provider is not (PaymentGatewayProviders.Fake or PaymentGatewayProviders.Zarinpal))
        {
            return ValidateOptionsResult.Fail(
                $"OnlinePayments:Provider '{options.Provider}' is unknown; use '{PaymentGatewayProviders.Fake}' or '{PaymentGatewayProviders.Zarinpal}'.");
        }

        var isZarinpal = options.Provider == PaymentGatewayProviders.Zarinpal;

        if (isZarinpal && !Guid.TryParseExact(options.Zarinpal.MerchantId, "D", out _))
        {
            return ValidateOptionsResult.Fail("OnlinePayments:Zarinpal:MerchantId, a UUID, is required when OnlinePayments:Provider is Zarinpal.");
        }

        if (environment.IsProduction() && options.Enabled && (!isZarinpal || options.Zarinpal.Sandbox))
        {
            return ValidateOptionsResult.Fail(
                "OnlinePayments:Enabled needs the real Zarinpal in Production: the fake gateway and the sandbox sell plans for no money.");
        }

        if ((options.Enabled || isZarinpal) && !(IsWebAddress(options.ReturnUrl) && IsWebAddress(options.ResultUrl)))
        {
            return ValidateOptionsResult.Fail(
                "OnlinePayments:ReturnUrl and OnlinePayments:ResultUrl, two full web addresses, are required to pay online.");
        }

        if (isZarinpal && !IsWebAddress(options.PayUrl))
        {
            return ValidateOptionsResult.Fail(
                "OnlinePayments:PayUrl, the full web address of the pay page on the gym's public domain, is required when OnlinePayments:Provider is Zarinpal.");
        }

        return ValidateOptionsResult.Success;
    }

    private static bool IsWebAddress(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);
}
