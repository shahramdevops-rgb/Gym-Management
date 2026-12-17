using Gym.Domain.Common;

namespace Gym.Domain.Tests.Common;

public sealed class JalaliMonthTests
{
    [Fact]
    public void Of_MidAzar_IsAzar()
    {
        JalaliMonth.Of(new DateOnly(2026, 12, 16)).ShouldBe(new JalaliMonth(1405, 9));
    }

    [Fact]
    public void FirstDayAndLastDay_Azar_AreItsFirstAndThirtieth()
    {
        var azar = new JalaliMonth(1405, 9);

        azar.FirstDay.ShouldBe(new DateOnly(2026, 11, 22));
        azar.LastDay.ShouldBe(new DateOnly(2026, 12, 21));
    }

    [Fact]
    public void LastDay_FirstHalfOfTheYear_IsThe31st()
    {
        var shahrivar = new JalaliMonth(1405, 6);

        JalaliCalendar.Parts(shahrivar.LastDay).ShouldBe((1405, 6, 31));
    }

    [Fact]
    public void LastDay_EsfandOfALeapYear_IsThe30th()
    {
        new JalaliMonth(1403, 12).LastDay.ShouldBe(new DateOnly(2025, 3, 20));
    }

    [Fact]
    public void LastDay_EsfandOfAnOrdinaryYear_IsThe29th()
    {
        JalaliCalendar.Parts(new JalaliMonth(1405, 12).LastDay).ShouldBe((1405, 12, 29));
    }

    [Fact]
    public void Previous_Farvardin_IsEsfandOfTheYearBefore()
    {
        new JalaliMonth(1406, 1).Previous().ShouldBe(new JalaliMonth(1405, 12));
    }

    [Fact]
    public void Next_Esfand_IsFarvardinOfTheNextYear()
    {
        new JalaliMonth(1405, 12).Next().ShouldBe(new JalaliMonth(1406, 1));
    }

    [Fact]
    public void Compare_EsfandAndTheNextFarvardin_EsfandIsEarlier()
    {
        (new JalaliMonth(1404, 12) < new JalaliMonth(1405, 1)).ShouldBeTrue();
        (new JalaliMonth(1405, 9) > new JalaliMonth(1405, 8)).ShouldBeTrue();
        (new JalaliMonth(1405, 9) <= new JalaliMonth(1405, 9)).ShouldBeTrue();
        (new JalaliMonth(1405, 9) >= new JalaliMonth(1405, 10)).ShouldBeFalse();
    }

    [Theory]
    [InlineData(1405, 0)]
    [InlineData(1405, 13)]
    [InlineData(1299, 1)]
    [InlineData(1500, 1)]
    public void IsValid_OutOfRange_IsFalse(int year, int month)
    {
        JalaliMonth.IsValid(year, month).ShouldBeFalse();
        Should.Throw<ArgumentOutOfRangeException>(() => new JalaliMonth(year, month));
    }
}
