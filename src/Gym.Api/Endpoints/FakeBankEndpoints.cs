using System.Net;

using Gym.Application.Common.Gateway;
using Gym.Infrastructure.OnlinePayments;

using Microsoft.Extensions.Options;

namespace Gym.Api.Endpoints;

/// <summary>
/// The pretend bank's page (roadmap 17.3): where <see cref="FakePaymentGateway"/> sends the member's
/// browser, so buying can be walked from end to end on the developer's machine and in the end-to-end
/// tests, with no gateway account and no money.
/// </summary>
/// <remarks>
/// <para>
/// <b>Never on the server.</b> «پرداخت» here is a plan for nothing, so in Production, or with the real
/// gateway chosen, these paths do not exist. Even if they did, buying could not be open with the
/// fake gateway there (<see cref="OnlinePaymentOptionsValidator"/>).
/// </para>
/// <para>
/// It comes back as Zarinpal does: through the return address of the settings, with <c>Authority</c> and
/// <c>Status</c>. «انصراف» leaves the payment «in bank», as Zarinpal's sandbox was seen to do.
/// </para>
/// </remarks>
public static class FakeBankEndpoints
{
    public static IEndpointRouteBuilder MapFakeBankEndpoints(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var options = app.Services.GetRequiredService<IOptions<OnlinePaymentOptions>>().Value;
        if (app.Environment.IsProduction() || options.Provider != PaymentGatewayProviders.Fake)
        {
            return app;
        }

        var bank = app.MapGroup($"{FakePaymentGateway.BankPath}/{{authority}}")
            .AllowAnonymous()
            .ExcludeFromDescription();

        bank.MapGet("/", (string authority, FakePaymentGateway gateway) =>
            gateway.Knows(authority)
                ? Results.Content(Page(authority), "text/html; charset=utf-8")
                : Results.NotFound());

        // Links, not a form: the app's security header allows a form to lead to its own host only, and
        // both of these go on to another.
        bank.MapGet("/pay", (string authority, FakePaymentGateway gateway) =>
        {
            if (!gateway.Knows(authority))
            {
                return Results.NotFound();
            }

            gateway.Tell(authority, GatewayPaymentState.Paid);

            return Return(options, authority, "OK");
        });

        bank.MapGet("/cancel", (string authority, FakePaymentGateway gateway) =>
            gateway.Knows(authority) ? Return(options, authority, "NOK") : Results.NotFound());

        return app;
    }

    private static IResult Return(OnlinePaymentOptions options, string authority, string status) =>
        Results.Redirect($"{options.ReturnUrl}?Authority={WebUtility.UrlEncode(authority)}&Status={status}");

    private static string Page(string authority)
    {
        var path = $"{FakePaymentGateway.BankPath}/{WebUtility.UrlEncode(authority)}";

        return $$"""
            <!doctype html>
            <html lang="fa" dir="rtl">
              <head>
                <meta charset="utf-8" />
                <meta name="viewport" content="width=device-width, initial-scale=1" />
                <title>بانک آزمایشی</title>
                <style>
                  body { font-family: system-ui, sans-serif; margin: 0; padding: 3rem 1rem; text-align: center; }
                  a { display: inline-block; margin: 0.5rem; padding: 0.75rem 1.5rem; border: 1px solid; border-radius: 0.5rem; }
                </style>
              </head>
              <body>
                <h1>بانک آزمایشی</h1>
                <p>اینجا پولی جابه‌جا نمی‌شود.</p>
                <a href="{{path}}/pay">پرداخت</a>
                <a href="{{path}}/cancel">انصراف</a>
              </body>
            </html>
            """;
    }
}
