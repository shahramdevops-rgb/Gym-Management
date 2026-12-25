using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Gym.Application.Common.Gateway;
using Gym.Domain.Payments;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Gym.Infrastructure.OnlinePayments;

/// <summary>
/// Zarinpal's REST API, version 4 (ADR 0012): <c>request</c> opens a payment, <c>inquiry</c> asks
/// about one, <c>verify</c> takes its money. The sandbox is the same API at another address.
/// </summary>
/// <remarks>
/// <para>
/// <b>Amounts go in Rials</b>, the currency named in the request. The guide gives the verify amount in
/// Rials whatever the request used, so one unit everywhere leaves nothing to guess.
/// </para>
/// <para>
/// <b><c>auto_verify: false</c> on every request</b>, whatever the terminal's panel says: a payment
/// the gym does not verify goes back to the member, instead of being kept for a plan that was never
/// written (BUSINESS_RULES.md §17).
/// </para>
/// <para>
/// <b>Two shapes of an answer.</b> What went well is an object in <c>data</c> with an empty array in
/// <c>errors</c>; what did not is the other way round. So the body is read as plain JSON and looked
/// at, not bound to a type. Nothing throws for a failed request: no usable answer is «not known».
/// </para>
/// </remarks>
public sealed partial class ZarinpalGateway(
    HttpClient http,
    IOptions<OnlinePaymentOptions> options,
    ILogger<ZarinpalGateway> logger) : IPaymentGateway
{
    public static readonly Uri RealAddress = new("https://payment.zarinpal.com/pg/v4/payment/");

    public static readonly Uri SandboxAddress = new("https://sandbox.zarinpal.com/pg/v4/payment/");

    /// <summary>
    /// The member waits on the other side of it. Well inside the two minutes the background job
    /// leaves a new payment alone.
    /// </summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    public const int Succeeded = 100;

    /// <summary>Verified by an earlier request: the same yes.</summary>
    public const int AlreadyVerified = 101;

    private const string RequestMethod = "request";
    private const string InquiryMethod = "inquiry";
    private const string VerifyMethod = "verify";

    private const string Rial = "IRR";
    private const int RialsPerToman = 10;

    public async Task<GatewayStart> StartAsync(GatewayPaymentRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var body = new PaymentRequestBody(
            options.Value.Zarinpal.MerchantId,
            ToRials(request.Amount),
            Rial,
            request.Description,
            options.Value.ReturnUrl,
            new RequestMetadata(AutoVerify: false, request.OrderId.ToString("D")));

        var data = await PostAsync(RequestMethod, body, cancellationToken);
        if (data is not { } answer || CodeOf(answer) != Succeeded || TextOf(answer, "authority") is not { } authority)
        {
            return GatewayStart.NotStarted;
        }

        if (authority.Length > OnlinePayment.AuthorityMaxLength)
        {
            // It could not be kept, so the payment could never be looked up again.
            LogUnusable(logger, RequestMethod);
            return GatewayStart.NotStarted;
        }

        return new GatewayStart(authority, PayUrl(authority));
    }

    public async Task<GatewayPaymentState> AskAsync(string authority, CancellationToken cancellationToken)
    {
        var data = await PostAsync(InquiryMethod, new InquiryBody(options.Value.Zarinpal.MerchantId, authority), cancellationToken);

        return data is { } answer ? ToState(TextOf(answer, "status")) : GatewayPaymentState.Unknown;
    }

    public async Task<GatewayVerification> VerifyAsync(string authority, decimal amount, CancellationToken cancellationToken)
    {
        var data = await PostAsync(
            VerifyMethod, new VerifyBody(options.Value.Zarinpal.MerchantId, ToRials(amount), authority), cancellationToken);
        if (data is not { } answer || CodeOf(answer) is not (Succeeded or AlreadyVerified))
        {
            return GatewayVerification.NotVerified;
        }

        // Neither of these may stand in the way of recording the money: one that does not fit is left out.
        return new GatewayVerification(
            true,
            Fitting(TextOf(answer, "ref_id"), Payment.ReferenceNumberMaxLength),
            Fitting(TextOf(answer, "card_pan"), OnlinePayment.CardNumberMaxLength));
    }

    internal static GatewayPaymentState ToState(string? status) => status switch
    {
        "IN_BANK" => GatewayPaymentState.InBank,
        "PAID" => GatewayPaymentState.Paid,
        "VERIFIED" => GatewayPaymentState.Verified,
        "FAILED" => GatewayPaymentState.Failed,
        "REVERSED" => GatewayPaymentState.Reversed,
        _ => GatewayPaymentState.Unknown,
    };

    /// <summary>
    /// The gym's own pay page, not Zarinpal's (ADR 0012): Zarinpal wants the member to arrive from the
    /// domain the gateway is registered for. After the <c>#</c>, which no browser sends to a server,
    /// so the authority stays out of every log on the way.
    /// </summary>
    private string PayUrl(string authority) => $"{options.Value.PayUrl}#{authority}";

    /// <summary>Whole Rials: <see cref="OnlinePayment.StartPlan"/> takes no other amount.</summary>
    private static long ToRials(decimal toman) => decimal.ToInt64(toman * RialsPerToman);

    private static string? Fitting(string? value, int maxLength) => value?.Length <= maxLength ? value : null;

    /// <summary>One question; the answer's <c>data</c>, or <c>null</c> (logged) when there is none to read.</summary>
    private async Task<JsonElement?> PostAsync<TBody>(string method, TBody body, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await http.PostAsJsonAsync($"{method}.json", body, cancellationToken);
            var answer = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);

            if (answer.ValueKind == JsonValueKind.Object
                && answer.TryGetProperty("data", out var data)
                && data.ValueKind == JsonValueKind.Object
                && data.EnumerateObject().Any())
            {
                return data;
            }

            // Its code and nothing else: the message may repeat what was sent.
            LogRefused(logger, method, (int)response.StatusCode, ErrorCodeOf(answer));
        }
        catch (HttpRequestException exception)
        {
            LogNoAnswer(logger, method, exception.HttpRequestError.ToString());
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            LogNoAnswer(logger, method, "timeout");
        }
        catch (JsonException)
        {
            LogUnusable(logger, method);
        }

        return null;
    }

    private static int? CodeOf(JsonElement element) =>
        element.TryGetProperty("code", out var code) && code.ValueKind == JsonValueKind.Number && code.TryGetInt32(out var value)
            ? value
            : null;

    /// <summary>A property as text, whether Zarinpal wrote it as a string or a number.</summary>
    private static string? TextOf(JsonElement element, string property)
    {
        if (!element.TryGetProperty(property, out var value))
        {
            return null;
        }

        var text = value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null,
        };

        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    private static string ErrorCodeOf(JsonElement answer) =>
        answer.ValueKind == JsonValueKind.Object
        && answer.TryGetProperty("errors", out var errors)
        && errors.ValueKind == JsonValueKind.Object
        && CodeOf(errors) is { } code
            ? code.ToString(CultureInfo.InvariantCulture)
            : "none";

    private sealed record PaymentRequestBody(
        [property: JsonPropertyName("merchant_id")] string MerchantId,
        [property: JsonPropertyName("amount")] long Amount,
        [property: JsonPropertyName("currency")] string Currency,
        [property: JsonPropertyName("description")] string Description,
        [property: JsonPropertyName("callback_url")] string CallbackUrl,
        [property: JsonPropertyName("metadata")] RequestMetadata Metadata);

    private sealed record RequestMetadata(
        [property: JsonPropertyName("auto_verify")] bool AutoVerify,
        [property: JsonPropertyName("order_id")] string OrderId);

    private sealed record InquiryBody(
        [property: JsonPropertyName("merchant_id")] string MerchantId,
        [property: JsonPropertyName("authority")] string Authority);

    private sealed record VerifyBody(
        [property: JsonPropertyName("merchant_id")] string MerchantId,
        [property: JsonPropertyName("amount")] long Amount,
        [property: JsonPropertyName("authority")] string Authority);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Zarinpal refused {Method}: HTTP {StatusCode}, code {ErrorCode}")]
    private static partial void LogRefused(ILogger logger, string method, int statusCode, string errorCode);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Zarinpal gave no answer to {Method}: {Reason}")]
    private static partial void LogNoAnswer(ILogger logger, string method, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Zarinpal's answer to {Method} could not be used")]
    private static partial void LogUnusable(ILogger logger, string method);
}
