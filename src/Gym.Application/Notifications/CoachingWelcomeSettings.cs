namespace Gym.Application.Notifications;

/// <summary>
/// One of the member's two SMS after a coaching request on the site, as the settings page sends it
/// (BUSINESS_RULES.md §15, task 15.7r): only on or off. «ثبت انتخاب مربی» and «ثبت درخواست تمدید»
/// each have their own, and each goes to the member's own number.
/// </summary>
public sealed record CoachingWelcomeSettings(bool Enabled);

/// <param name="MorningSendTime">10:00, fixed: when the SMS for a request made after 22:00 goes.</param>
public sealed record CoachingWelcomeSettingsResponse(bool Enabled, TimeOnly MorningSendTime);
