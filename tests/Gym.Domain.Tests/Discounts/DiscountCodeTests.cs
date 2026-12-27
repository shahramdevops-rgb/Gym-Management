using Gym.Domain.Discounts;
using Gym.Domain.Payments;
using Gym.Domain.Subscriptions;

namespace Gym.Domain.Tests.Discounts;

/// <summary>BUSINESS_RULES.md §3 <i>Discount codes</i>, roadmap 17.8.</summary>
public sealed class DiscountCodeTests
{
    private static readonly DateOnly Today = new(2026, 12, 27);
    private static readonly DateTimeOffset Now = new(2026, 12, 27, 9, 0, 0, TimeSpan.Zero);
    private static readonly Guid Reza = Guid.CreateVersion7();
    private static readonly Guid Sara = Guid.CreateVersion7();

    [Theory]
    [InlineData(" yalda ", "YALDA")]
    [InlineData("Yalda۱۴۰۵", "YALDA1405")]
    [InlineData("a٢b", "A2B")]
    // Copied from a Persian message, with its invisible right-to-left mark and zero-width space.
    [InlineData("\u200fYALDA\u200b", "YALDA")]
    public void Create_ACodeInAnySpelling_KeepsOneSpelling(string typed, string kept) =>
        Percent(20, code: typed).Code.ShouldBe(kept);

    [Theory]
    [InlineData("")]
    [InlineData("ab")]
    [InlineData("abcdefghijklmnopqrstu")]
    [InlineData("یلدا")]
    [InlineData("YAL DA")]
    [InlineData("YALDA-5")]
    public void Create_ACodeThatIsNotLatinLettersAndDigits_IsRefused(string code) =>
        Create(code: code).Error.ShouldBe(DiscountErrors.CodeInvalid);

    [Theory]
    [InlineData(1, true)]
    [InlineData(99, true)]
    [InlineData(0, false)]
    [InlineData(100, false)]
    [InlineData(-5, false)]
    [InlineData(12.5, false)]
    public void Create_APercentage_IsAWholeOneUnderAHundred(double value, bool isValid)
    {
        var created = Create(value: (decimal)value);

        created.IsSuccess.ShouldBe(isValid);
        if (!isValid)
        {
            created.Error.ShouldBe(DiscountErrors.PercentInvalid);
        }
    }

    [Theory]
    [InlineData(100_000, true)]
    [InlineData(0, false)]
    [InlineData(-1, false)]
    [InlineData(1000.5, false)]
    [InlineData(100_000_001, false)]
    public void Create_AnAmount_IsWholeTomanAboveZero(double value, bool isValid) =>
        Create(DiscountKind.Amount, (decimal)value).IsSuccess.ShouldBe(isValid);

    [Fact]
    public void Create_ALastDay_MayBeTodayAndNotBefore()
    {
        Create(lastDay: Today).IsSuccess.ShouldBeTrue();
        Create(lastDay: Today.AddDays(-1)).Error.ShouldBe(DiscountErrors.LastDayInPast);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(1, true)]
    [InlineData(0, false)]
    [InlineData(100_001, false)]
    public void Create_TheMostUses_IsAtLeastOneOrNotCounted(int? maxUses, bool isValid) =>
        Create(maxUses: maxUses).IsSuccess.ShouldBe(isValid);

    [Fact]
    public void EnsureUsableBy_StoppedPastItsLastDayOrAnotherMembers_SaysWhy()
    {
        var anyones = Percent(20);
        var rezas = Create(memberId: Reza).Value;

        anyones.EnsureUsableBy(Sara, anyones.LastDay).IsSuccess.ShouldBeTrue();
        anyones.EnsureUsableBy(Sara, anyones.LastDay.AddDays(1)).Error.ShouldBe(DiscountErrors.Expired);
        rezas.EnsureUsableBy(Reza, Today).IsSuccess.ShouldBeTrue();
        rezas.EnsureUsableBy(Sara, Today).Error.ShouldBe(DiscountErrors.NotForThisMember);

        anyones.Stop(Now);
        anyones.EnsureUsableBy(Sara, Today).Error.ShouldBe(DiscountErrors.Stopped);
        anyones.Resume();
        anyones.EnsureUsableBy(Sara, Today).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public void Stop_Twice_KeepsTheFirstMoment()
    {
        var code = Percent(20);

        code.Stop(Now);
        code.Stop(Now.AddHours(1));

        code.StoppedAt.ShouldBe(Now);
    }

    [Theory]
    [InlineData(20, 1_080_000, 216_000)]
    // 33% of 1,000,001 is 330,000.33: nobody is asked for a part of a Toman.
    [InlineData(33, 1_000_001, 330_000)]
    [InlineData(99, 1_000_000, 990_000)]
    public void ApplyTo_APercentage_IsRoundedDownToAToman(int percent, int price, int off)
    {
        var code = Percent(percent);

        code.ApplyTo(price).Value.ShouldBe(new AppliedDiscount(code.Id, off));
    }

    [Theory]
    [InlineData(100_000, true)]
    [InlineData(100_001, true)]
    [InlineData(99_999, false)]
    public void ApplyTo_AnAmount_LeavesSomethingToPay(int price, bool isApplied)
    {
        var applied = Create(DiscountKind.Amount, 99_999m).Value.ApplyTo(price);

        applied.IsSuccess.ShouldBe(isApplied);
        if (!isApplied)
        {
            applied.Error.ShouldBe(DiscountErrors.CoversTheWholePrice);
        }
    }

    [Fact]
    public void ApplyTo_APlanPricedAtZero_TakesNothingOff() =>
        Percent(20).ApplyTo(0m).Error.ShouldBe(DiscountErrors.CoversTheWholePrice);

    [Fact]
    public void CreateMembership_WithADiscount_KeepsTheThreeFigures()
    {
        var codeId = Guid.CreateVersion7();

        var plan = Subscription.CreateMembership(Reza, 12, 90_000m, Today, new AppliedDiscount(codeId, 216_000m)).Value;

        (plan.FullPrice, plan.DiscountAmount, plan.Price, plan.DiscountCodeId).ShouldBe((1_080_000m, 216_000m, 864_000m, codeId));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1_080_000)]
    public void CreateMembership_WithADiscountOfAnotherPrice_Throws(int amount) =>
        Should.Throw<InvalidOperationException>(() =>
            Subscription.CreateMembership(Reza, 12, 90_000m, Today, new AppliedDiscount(Guid.CreateVersion7(), amount)));

    [Fact]
    public void StartPlan_WithADiscount_AsksTheBankForWhatIsLeft()
    {
        var discount = new AppliedDiscount(Guid.CreateVersion7(), 216_000m);

        var payment = OnlinePayment.StartPlan(Reza, 12, 90_000m, Now, discount).Value;

        (payment.Amount, payment.DiscountAmount, payment.Discount).ShouldBe((864_000m, 216_000m, discount));
        OnlinePayment.StartPlan(Reza, 12, 90_000m, Now).Value.Discount.ShouldBeNull();
    }

    [Fact]
    public void StartPlan_LeftWithLessThanTheGatewayTakes_IsRefused() =>
        OnlinePayment.StartPlan(Reza, 12, 90_000m, Now, new AppliedDiscount(Guid.CreateVersion7(), 1_079_001m))
            .Error.ShouldBe(OnlinePaymentErrors.AmountNotPayable);

    private static DiscountCode Percent(int percent, string code = "YALDA") => Create(value: percent, code: code).Value;

    private static Gym.Domain.Common.Result<DiscountCode> Create(
        DiscountKind kind = DiscountKind.Percent, decimal value = 20m, string code = "YALDA", DateOnly? lastDay = null,
        int? maxUses = null, Guid? memberId = null) =>
        DiscountCode.Create(code, kind, value, lastDay ?? Today.AddDays(7), maxUses, memberId, Today);
}
