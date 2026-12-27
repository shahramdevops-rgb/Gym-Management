using Gym.Domain.Common;

namespace Gym.Domain.Payments;

/// <summary>What a member's wallet refuses (BUSINESS_RULES.md §18).</summary>
public static class WalletErrors
{
    // ---- Charging and giving back ----

    /// <summary>The Owner's switch is off. It stops charging and nothing else.</summary>
    public static readonly Error Off = Error.BusinessRule(
        "Wallet.Off",
        "Charging a wallet is switched off.");

    public static readonly Error ChargeTooSmall = Error.BusinessRule(
        "Wallet.ChargeTooSmall",
        "The charge is less than the least the gym accepts.");

    public static readonly Error ChargeTooLarge = Error.BusinessRule(
        "Wallet.ChargeTooLarge",
        "The charge is more than the most the gym accepts at once.");

    public static readonly Error BalanceTooLarge = Error.BusinessRule(
        "Wallet.BalanceTooLarge",
        "This charge would put more on the wallet than it may hold.");

    /// <summary>A balance is never below zero, whether money is spent or given back.</summary>
    public static readonly Error NotEnoughBalance = Error.BusinessRule(
        "Wallet.NotEnoughBalance",
        "The wallet holds less than this amount.");

    /// <summary>
    /// The same charge or giving back sent twice, because the answer to the first was lost: it is
    /// written already, and only once (BUSINESS_RULES.md §18).
    /// </summary>
    public static readonly Error AlreadyEntered = Error.Conflict(
        "Wallet.AlreadyEntered",
        "This request was already entered; it was not written again.");

    /// <summary>
    /// The same request sent again after the desk changed its amount or method: what is written is the
    /// first one, and the desk must not take it for this one.
    /// </summary>
    public static readonly Error AlreadyEnteredDifferently = Error.Conflict(
        "Wallet.AlreadyEnteredDifferently",
        "This request was already entered with another amount or method; nothing was written now.");

    public static readonly Error RequestIdRequired = Error.Validation(
        "Wallet.RequestIdRequired",
        "Send a new id with each charge or withdrawal, and the same one when sending it again.");

    // ---- Charging it online ----

    /// <summary>
    /// One of the three it needs is off: the wallet, charging it online, or the gateway itself (§18
    /// <i>Switching it on</i>).
    /// </summary>
    public static readonly Error OnlineClosed = Error.BusinessRule(
        "Wallet.OnlineClosed",
        "Charging a wallet online is not open.");

    /// <summary>
    /// The bank, asked as this charge started, said an earlier one of the member's was paid. It is on the
    /// wallet now, so this one would most likely be paid by mistake.
    /// </summary>
    public static readonly Error EarlierChargeRecorded = Error.BusinessRule(
        "Wallet.EarlierChargeRecorded",
        "An earlier online charge of this member was found paid and has just been put on the wallet, so another was not started.");

    /// <summary>
    /// The bank has the money of an earlier charge and its last word has not been heard yet: that charge
    /// is still on its way to the wallet, so another would most likely be the same wish paid twice.
    /// </summary>
    public static readonly Error EarlierChargeUnsettled = Error.BusinessRule(
        "Wallet.EarlierChargeUnsettled",
        "An earlier online charge of this member is paid and still being verified, so another was not started.");

    // ---- Giving back one that was charged online (§18 "Money back") ----

    /// <summary>In cash it would be a way to turn anyone's card into cash.</summary>
    public static readonly Error BankTransferOnly = Error.BusinessRule(
        "Wallet.BankTransferOnly",
        "A wallet that was ever charged online is given back by bank transfer only.");

    public static readonly Error TrackingNumberRequired = Error.BusinessRule(
        "Wallet.TrackingNumberRequired",
        "The bank transfer that gives this wallet's money back needs its tracking number.");

    /// <summary>Only what the desk itself took, and has not given back yet, can be put right this way.</summary>
    public static readonly Error MoreThanTheDeskTook = Error.BusinessRule(
        "Wallet.MoreThanTheDeskTook",
        "The desk took less than this for the wallet by this method, so there is no such mistake to correct.");

    // ---- Paying from it ----

    /// <summary>فروشگاه, آنالیز and متفرقه: that money is someone else's.</summary>
    public static readonly Error CannotPayForThis = Error.BusinessRule(
        "Wallet.CannotPayForThis",
        "A wallet does not pay for this kind of item.");

    /// <summary>A guest and a walk-in have no account, so they have no wallet.</summary>
    public static readonly Error OnlyForMembers = Error.BusinessRule(
        "Wallet.OnlyForMembers",
        "Only a member has a wallet; this item belongs to none.");

    // ---- The settings ----

    public static readonly Error LimitsRequired = Error.Validation(
        "Wallet.LimitsRequired",
        "Set the least and the most of a charge and the most a wallet may hold before switching it on.");

    public static readonly Error MinChargeAboveMax = Error.Validation(
        "Wallet.MinChargeAboveMax",
        "The least of a charge must not be more than the most of a charge.");

    public static readonly Error MaxChargeAboveMaxBalance = Error.Validation(
        "Wallet.MaxChargeAboveMaxBalance",
        "The most of a charge must not be more than the most a wallet may hold.");

    /// <summary>Otherwise the largest plan could not be paid from a wallet.</summary>
    public static readonly Error MaxBalanceBelowLargestPlan = Error.BusinessRule(
        "Wallet.MaxBalanceBelowLargestPlan",
        "The most a wallet may hold must not be less than the price of the largest plan.");

    /// <summary>Two people saved the settings at the same moment; the second save is refused.</summary>
    public static readonly Error SettingsChangedConcurrently = Error.Conflict(
        "Wallet.SettingsChangedConcurrently",
        "The wallet's settings were changed by someone else at the same moment. Reload and try again.");
}
