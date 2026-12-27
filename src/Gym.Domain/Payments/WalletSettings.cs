using Gym.Domain.Common;
using Gym.Domain.Pricing;

namespace Gym.Domain.Payments;

/// <summary>
/// The gym's two wallet switches and three limits (BUSINESS_RULES.md §18 <i>The limits</i>): the least
/// and the most of one charge, and the most a wallet may hold. The Owner sets them on the settings
/// screen.
/// </summary>
/// <remarks>
/// <para>
/// <b>One row.</b> Like the price list, there is exactly one, seeded by the migration with
/// <see cref="TheId"/>, switched off and with every limit empty. A check constraint on the id makes
/// the database refuse a second one.
/// </para>
/// <para>
/// <b>Off until the Owner has chosen the limits.</b> They are the gym's own numbers, so none is made
/// up here, and the switch cannot be turned on while one is missing.
/// </para>
/// <para>
/// <b>The switches only stop charging.</b> What is already on a wallet is its member's money, so
/// spending it and giving it back never ask this row anything. Neither does money that was already at
/// the bank when one of them went off.
/// </para>
/// </remarks>
public sealed class WalletSettings : Entity
{
    /// <summary>The id of the one row, seeded by the migration.</summary>
    public static readonly Guid TheId = new("5d0a7e36-91c4-4b2f-a8d3-6e1f4c9b7205");

    // For EF Core. The row comes from the migration, so no code creates one.
    private WalletSettings()
    {
    }

    public bool IsEnabled { get; private set; }

    /// <summary>
    /// The second switch (§18 <i>Switching it on</i>): members charge their wallets in the app, through the
    /// gateway. Never on while the wallet is off.
    /// </summary>
    public bool IsOnlineEnabled { get; private set; }

    /// <summary>The least one charge may be.</summary>
    public decimal? MinCharge { get; private set; }

    /// <summary>The most one charge may be.</summary>
    public decimal? MaxCharge { get; private set; }

    /// <summary>The most a wallet may hold, as the Owner set it. See <see cref="MaxBalanceFor"/>.</summary>
    public decimal? MaxBalance { get; private set; }

    /// <summary>Postgres <c>xmin</c>, so a stale edit cannot overwrite a newer one.</summary>
    public uint Version { get; private set; }

    /// <summary>
    /// Sets the switches and the limits together, as the settings form sends them. One bad value
    /// refuses the whole edit, so nothing is half saved.
    /// </summary>
    /// <param name="isOnlineEnabled">
    /// Goes off with the wallet, whatever is sent: switching the wallet on again months later must not
    /// open the gateway for it unasked.
    /// </param>
    /// <param name="limits">The three amounts; a <c>null</c> one is not chosen yet.</param>
    /// <param name="largestPlanPrice">
    /// <see cref="PriceList.LargestPlanPrice"/> as it is today; <c>null</c> while there is no session
    /// price.
    /// </param>
    public Result Update(bool isEnabled, bool isOnlineEnabled, WalletLimits limits, decimal? largestPlanPrice)
    {
        ArgumentNullException.ThrowIfNull(limits);

        if (CheckLimits(limits) is { } error)
        {
            return Result.Failure(error);
        }

        if (isEnabled && !limits.AreComplete)
        {
            return Result.Failure(WalletErrors.LimitsRequired);
        }

        // Asked only of a new figure. The session price may have gone up since this one was chosen,
        // and the Owner must still be able to switch the wallet off without touching it.
        if (limits.MaxBalance != MaxBalance && limits.MaxBalance < largestPlanPrice)
        {
            return Result.Failure(WalletErrors.MaxBalanceBelowLargestPlan);
        }

        IsEnabled = isEnabled;
        IsOnlineEnabled = isEnabled && isOnlineEnabled;
        MinCharge = limits.MinCharge;
        MaxCharge = limits.MaxCharge;
        MaxBalance = limits.MaxBalance;

        return Result.Success();
    }

    /// <summary>
    /// The most a wallet may hold today: what the Owner set, or the price of the largest plan when
    /// the prices have gone past it since. Otherwise that plan could no longer be paid from a wallet
    /// (BUSINESS_RULES.md §18). <c>null</c> while the Owner has set none.
    /// </summary>
    public decimal? MaxBalanceFor(decimal? largestPlanPrice) =>
        largestPlanPrice > MaxBalance ? largestPlanPrice : MaxBalance;

    /// <summary>
    /// Whether <paramref name="amount"/> may be put on a wallet that holds <paramref name="balance"/>
    /// now. Only a charge is asked: money a cancellation returns is the member's own and always goes
    /// back, however full the wallet is.
    /// </summary>
    /// <param name="balance">
    /// Less the debts the charge pays at once (§18 <i>By itself</i>), since that much does not stay on the
    /// wallet; below zero when more is owed than it holds.
    /// </param>
    public Result CheckCharge(decimal amount, decimal balance, decimal? largestPlanPrice)
    {
        if (!IsEnabled)
        {
            return Result.Failure(WalletErrors.Off);
        }

        if (amount < MinCharge)
        {
            return Result.Failure(WalletErrors.ChargeTooSmall);
        }

        if (amount > MaxCharge)
        {
            return Result.Failure(WalletErrors.ChargeTooLarge);
        }

        return balance + amount > MaxBalanceFor(largestPlanPrice)
            ? Result.Failure(WalletErrors.BalanceTooLarge)
            : Result.Success();
    }

    /// <summary>
    /// The least and the most the member may charge online now, for the app to say before anyone goes to
    /// the bank: the Owner's limits, what still fits on the wallet, and what the gateway takes at once.
    /// <see cref="CheckCharge"/> decides again when they start.
    /// </summary>
    /// <param name="balance">As in <see cref="CheckCharge"/>.</param>
    /// <returns><c>null</c> while a wallet is not charged online.</returns>
    public OnlineChargeRange? OnlineRangeFor(decimal balance, decimal? largestPlanPrice)
    {
        if (!IsOnlineEnabled || MinCharge is not { } min || MaxCharge is not { } max || MaxBalanceFor(largestPlanPrice) is not { } maxBalance)
        {
            return null;
        }

        return new OnlineChargeRange(
            Math.Max(min, OnlinePayment.MinAmount),
            Math.Max(0m, Math.Min(Math.Min(max, OnlinePayment.MaxAmount), maxBalance - balance)));
    }

    /// <summary>
    /// The rules the three amounts follow on their own: each a valid amount of money, and none past
    /// the next. A missing one is not compared.
    /// </summary>
    private static Error? CheckLimits(WalletLimits limits)
    {
        foreach (var amount in new[] { limits.MinCharge, limits.MaxCharge, limits.MaxBalance })
        {
            if (amount is { } given && Payment.CheckAmount(given) is { } error)
            {
                return error;
            }
        }

        if (limits.MinCharge > limits.MaxCharge)
        {
            return WalletErrors.MinChargeAboveMax;
        }

        return limits.MaxCharge > limits.MaxBalance ? WalletErrors.MaxChargeAboveMaxBalance : null;
    }
}

/// <summary>
/// What one online charge may be. When <paramref name="Max"/> is below <paramref name="Min"/> nothing fits:
/// the wallet is full.
/// </summary>
public sealed record OnlineChargeRange(decimal Min, decimal Max);

/// <summary>The three amounts of the settings form; <c>null</c> where none is chosen yet.</summary>
public sealed record WalletLimits(decimal? MinCharge, decimal? MaxCharge, decimal? MaxBalance)
{
    public bool AreComplete => MinCharge is not null && MaxCharge is not null && MaxBalance is not null;
}
