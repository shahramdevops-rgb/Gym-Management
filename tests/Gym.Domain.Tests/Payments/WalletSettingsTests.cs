using Gym.Domain.Payments;

namespace Gym.Domain.Tests.Payments;

/// <summary>The wallet's switch and limits (BUSINESS_RULES.md §18 <i>The limits</i>).</summary>
public sealed class WalletSettingsTests
{
    private const decimal LargestPlan = 3_000_000m;

    private static readonly WalletLimits Limits = new(100_000m, 2_000_000m, 5_000_000m);

    // ---- The Owner's edit ----

    [Fact]
    public void NewSettings_BeforeTheOwnerSetsThem_AreOffWithNoLimit()
    {
        var settings = Empty();

        settings.IsEnabled.ShouldBeFalse();
        settings.MinCharge.ShouldBeNull();
        settings.MaxCharge.ShouldBeNull();
        settings.MaxBalance.ShouldBeNull();
    }

    [Fact]
    public void Update_CompleteLimits_SetsThemAndSwitchesOn()
    {
        var settings = Empty();

        settings.Update(isEnabled: true, Limits, LargestPlan).IsSuccess.ShouldBeTrue();

        settings.IsEnabled.ShouldBeTrue();
        settings.MinCharge.ShouldBe(100_000m);
        settings.MaxCharge.ShouldBe(2_000_000m);
        settings.MaxBalance.ShouldBe(5_000_000m);
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void Update_OnWithOneLimitMissing_FailsAndStaysOff(bool noMin, bool noMax, bool noBalance)
    {
        var settings = Empty();
        var limits = new WalletLimits(
            noMin ? null : Limits.MinCharge, noMax ? null : Limits.MaxCharge, noBalance ? null : Limits.MaxBalance);

        settings.Update(isEnabled: true, limits, LargestPlan).Error.ShouldBe(WalletErrors.LimitsRequired);

        settings.IsEnabled.ShouldBeFalse();
    }

    [Fact]
    public void Update_OffWithSomeLimitsMissing_Succeeds()
    {
        // Half the form may be filled today and the rest tomorrow, as long as it stays off.
        var settings = Empty();

        settings.Update(isEnabled: false, new WalletLimits(100_000m, null, null), LargestPlan).IsSuccess.ShouldBeTrue();

        settings.MinCharge.ShouldBe(100_000m);
    }

    [Fact]
    public void Update_LimitsPastEachOther_NamesTheOneThatIsWrong()
    {
        var settings = Empty();

        settings.Update(false, Limits with { MinCharge = 2_000_001m }, LargestPlan)
            .Error.ShouldBe(WalletErrors.MinChargeAboveMax);
        settings.Update(false, Limits with { MaxCharge = 5_000_001m }, LargestPlan)
            .Error.ShouldBe(WalletErrors.MaxChargeAboveMaxBalance);
        settings.MinCharge.ShouldBeNull();
    }

    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(1, -1, 1)]
    [InlineData(1, 1, 0)]
    public void Update_LimitNotPositive_FailsWithAmountNotPositive(int min, int max, int balance)
    {
        Empty().Update(false, new WalletLimits(min, max, balance), largestPlanPrice: null)
            .Error.ShouldBe(PaymentErrors.AmountNotPositive);
    }

    [Fact]
    public void Update_EqualLimits_Succeeds() =>
        Empty().Update(true, new WalletLimits(LargestPlan, LargestPlan, LargestPlan), LargestPlan).IsSuccess.ShouldBeTrue();

    // ---- The largest plan ----

    [Fact]
    public void Update_NewMaxBalanceBelowTheLargestPlan_Fails()
    {
        var settings = Empty();

        settings.Update(false, Limits with { MaxBalance = LargestPlan - 1 }, LargestPlan)
            .Error.ShouldBe(WalletErrors.MaxBalanceBelowLargestPlan);

        settings.MaxBalance.ShouldBeNull();
    }

    [Fact]
    public void Update_NoSessionPriceYet_ComparesWithNothing() =>
        Empty().Update(true, new WalletLimits(1m, 2m, 3m), largestPlanPrice: null).IsSuccess.ShouldBeTrue();

    [Fact]
    public void Update_SwitchedOffAfterThePricesPassedTheMaxBalance_Succeeds()
    {
        // The session price went up since: the Owner must still be able to switch the wallet off.
        var settings = On();

        settings.Update(isEnabled: false, Limits, largestPlanPrice: 9_000_000m).IsSuccess.ShouldBeTrue();

        settings.IsEnabled.ShouldBeFalse();
    }

    [Theory]
    [InlineData(4_000_000, 5_000_000)]
    [InlineData(5_000_000, 5_000_000)]
    [InlineData(6_000_000, 6_000_000)]
    public void MaxBalanceFor_LargestPlanAgainstTheSetLimit_IsTheLargerOne(int largestPlan, int expected) =>
        On().MaxBalanceFor(largestPlan).ShouldBe(expected);

    [Fact]
    public void MaxBalanceFor_NoSessionPrice_IsTheSetLimit() => On().MaxBalanceFor(null).ShouldBe(5_000_000m);

    // ---- A charge ----

    [Fact]
    public void CheckCharge_SwitchedOff_FailsWithOff()
    {
        var settings = On();
        settings.Update(isEnabled: false, Limits, LargestPlan);

        settings.CheckCharge(500_000m, balance: 0m, LargestPlan).Error.ShouldBe(WalletErrors.Off);
    }

    [Fact]
    public void CheckCharge_ExactlyTheLeastOrTheMost_Succeeds()
    {
        On().CheckCharge(100_000m, balance: 0m, LargestPlan).IsSuccess.ShouldBeTrue();
        On().CheckCharge(2_000_000m, balance: 3_000_000m, LargestPlan).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void CheckCharge_OutsideTheLimits_SaysWhichOne()
    {
        On().CheckCharge(99_999m, balance: 0m, LargestPlan).Error.ShouldBe(WalletErrors.ChargeTooSmall);
        On().CheckCharge(2_000_001m, balance: 0m, LargestPlan).Error.ShouldBe(WalletErrors.ChargeTooLarge);
        On().CheckCharge(2_000_000m, balance: 3_000_001m, LargestPlan).Error.ShouldBe(WalletErrors.BalanceTooLarge);
    }

    [Fact]
    public void CheckCharge_LargestPlanAboveTheSetLimit_LetsTheWalletHoldThatMuch()
    {
        // Otherwise the 30-session plan could not be paid from any wallet.
        On().CheckCharge(1_000_000m, balance: 5_000_000m, largestPlanPrice: 6_000_000m).IsSuccess.ShouldBeTrue();
        On().CheckCharge(1_000_001m, balance: 5_000_000m, largestPlanPrice: 6_000_000m)
            .Error.ShouldBe(WalletErrors.BalanceTooLarge);
    }

    // ---- Helpers ----

    /// <summary>The seeded row: the entity has no public way to make one, as EF Core reads it.</summary>
    private static WalletSettings Empty() =>
        (WalletSettings)Activator.CreateInstance(typeof(WalletSettings), nonPublic: true)!;

    private static WalletSettings On()
    {
        var settings = Empty();
        settings.Update(isEnabled: true, Limits, LargestPlan).IsSuccess.ShouldBeTrue();

        return settings;
    }
}
