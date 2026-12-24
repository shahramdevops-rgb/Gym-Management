namespace Gym.Application.Notifications;

/// <summary>
/// The wallet's SMS row on the settings page as the page sends it (BUSINESS_RULES.md §18 <i>The SMS
/// for a charge</i>, task 18.3): only on or off. It goes to the member's own number, at the charge.
/// </summary>
public sealed record WalletChargeSettings(bool Enabled);

/// <param name="MorningSendTime">10:00, fixed: when the SMS for a charge made after 22:00 goes.</param>
public sealed record WalletChargeSettingsResponse(bool Enabled, TimeOnly MorningSendTime);
