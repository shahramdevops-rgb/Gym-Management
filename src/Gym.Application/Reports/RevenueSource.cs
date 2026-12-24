namespace Gym.Application.Reports;

/// <summary>
/// What money was received for (BUSINESS_RULES.md §12 <i>Financial report</i>). A payment points at
/// a subscription, a service charge or a cafe order; the report splits the first by whether it is a
/// single visit and the second by its kind, so the Owner reads seven figures, not three. An eighth
/// is money on no item: a member's wallet charged (§18).
/// </summary>
public enum RevenueSource
{
    /// <summary>A membership plan (فروش پلن).</summary>
    Membership,

    /// <summary>A single visit (تک‌جلسه‌ای), apart from membership.</summary>
    SingleSession,

    /// <summary>هوازی.</summary>
    Cardio,

    /// <summary>فروشگاه.</summary>
    Miscellaneous,

    /// <summary>آنالیز.</summary>
    Analysis,

    /// <summary>متفرقه (task 6.5.36).</summary>
    Other,

    /// <summary>بوفه.</summary>
    Cafe,

    /// <summary>
    /// شارژ کیف پول: money put on members' wallets less what was given back (§18). What is later
    /// paid from a wallet is not received again, so it is in none of the other sources' money.
    /// </summary>
    WalletCharge,
}
