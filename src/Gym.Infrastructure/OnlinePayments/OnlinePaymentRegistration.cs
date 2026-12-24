using Gym.Application.Common;
using Gym.Application.Common.Gateway;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Gym.Infrastructure.OnlinePayments;

/// <summary>Which gateway the app uses (BUSINESS_RULES.md §17), in one place, as <c>SmsRegistration</c> is for the SMS.</summary>
public static class OnlinePaymentRegistration
{
    public static IServiceCollection AddOnlinePayments(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        services.AddOptions<OnlinePaymentOptions>()
            .Bind(configuration.GetSection(OnlinePaymentOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<OnlinePaymentOptions>, OnlinePaymentOptionsValidator>();
        services.AddSingleton<IOnlinePaymentPolicy, OnlinePaymentPolicy>();

        // A singleton, because it is the bank: what was paid has to be there for the next request.
        services.AddSingleton<FakePaymentGateway>();

        services.AddHttpClient<ZarinpalGateway>((provider, client) =>
        {
            var options = provider.GetRequiredService<IOptions<OnlinePaymentOptions>>().Value;
            client.BaseAddress = options.Zarinpal.Sandbox ? ZarinpalGateway.SandboxAddress : ZarinpalGateway.RealAddress;
            client.Timeout = ZarinpalGateway.Timeout;
        });

        services.AddScoped<IPaymentGateway>(provider =>
            provider.GetRequiredService<IOptions<OnlinePaymentOptions>>().Value.Provider == PaymentGatewayProviders.Zarinpal
                ? provider.GetRequiredService<ZarinpalGateway>()
                : provider.GetRequiredService<FakePaymentGateway>());

        return services;
    }
}
