using Gym.Application.Common;

using Microsoft.Extensions.Options;

namespace Gym.Infrastructure.OnlinePayments;

public sealed class OnlinePaymentPolicy(IOptions<OnlinePaymentOptions> options) : IOnlinePaymentPolicy
{
    public bool IsOpen => options.Value.Enabled;
}
