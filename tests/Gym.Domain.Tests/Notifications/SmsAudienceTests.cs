using Gym.Domain.Coaching;
using Gym.Domain.Common;
using Gym.Domain.Expenses;
using Gym.Domain.Notifications;
using Gym.Domain.Payables;
using Gym.Domain.Subscriptions;

namespace Gym.Domain.Tests.Notifications;

/// <summary>BUSINESS_RULES.md §10 <i>The four kinds</i>: who is due which SMS today.</summary>
public sealed class SmsAudienceTests
{
    private const int Sessions = 10;
    private const int Days = 30;
    private static readonly DateOnly Today = new(2026, 10, 6);
    private static readonly DateTimeOffset Now = new(2026, 10, 6, 7, 0, 0, TimeSpan.Zero);
    private static readonly Guid MemberId = Guid.NewGuid();
    private static readonly Guid UserId = Guid.NewGuid();

    // ---- Subscription running out ----

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void IsRunningOut_EndingWithinTheDays_IsTrue(int daysLeft)
    {
        SmsAudience.IsRunningOut(EndingIn(daysLeft), Today, daysBefore: 3).ShouldBeTrue();
    }

    [Fact]
    public void IsRunningOut_EndingADayAfterTheWindow_IsFalse()
    {
        SmsAudience.IsRunningOut(EndingIn(4), Today, daysBefore: 3).ShouldBeFalse();
    }

    [Fact]
    public void IsRunningOut_Frozen_IsFalse()
    {
        var subscription = EndingIn(2);
        subscription.Freeze(Today, maxFreezeDays: 30).IsSuccess.ShouldBeTrue();

        SmsAudience.IsRunningOut(subscription, Today, daysBefore: 3).ShouldBeFalse();
    }

    [Fact]
    public void IsRunningOut_Queued_IsFalse()
    {
        var queued = Subscription.CreateMembership(MemberId, Sessions, 1m, Today.AddDays(1)).Value;

        SmsAudience.IsRunningOut(queued, Today, daysBefore: 30).ShouldBeFalse();
    }

    [Fact]
    public void IsRunningOut_Ended_IsFalse()
    {
        SmsAudience.IsRunningOut(EndingIn(-1), Today, daysBefore: 3).ShouldBeFalse();
    }

    [Fact]
    public void IsRunningOut_Cancelled_IsFalse()
    {
        var subscription = EndingIn(2);
        subscription.Cancel("اشتباه ثبت شد", Today, Now).IsSuccess.ShouldBeTrue();

        SmsAudience.IsRunningOut(subscription, Today, daysBefore: 3).ShouldBeFalse();
    }

    [Fact]
    public void IsRunningOut_UsedUp_IsFalse()
    {
        SmsAudience.IsRunningOut(WithSessionsLeft(0, daysLeft: 2), Today, daysBefore: 3).ShouldBeFalse();
    }

    [Fact]
    public void IsRunningOut_SingleVisit_IsFalse()
    {
        var visit = Subscription.CreateSingleVisit(MemberId, 1m, Today).Value;

        SmsAudience.IsRunningOut(visit, Today, daysBefore: 30).ShouldBeFalse();
    }

    [Fact]
    public void IsRunningOut_FreePlan_IsFalse()
    {
        // §4 Free plan (task 6.5.39): the message invites a paid renewal.
        var free = FreeEndingIn(2);

        SmsAudience.IsRunningOut(free, Today, daysBefore: 3).ShouldBeFalse();
    }

    [Fact]
    public void IsRunningOut_PaidPlanPricedAtZero_IsTrue()
    {
        // Only the Owner's free plan is left out: a plan sold while the session price was 0 is a sale.
        var pricedAtZero = Subscription.CreateMembership(MemberId, Sessions, 0m, Today.AddDays(2 - Days + 1)).Value;

        SmsAudience.IsRunningOut(pricedAtZero, Today, daysBefore: 3).ShouldBeTrue();
    }

    // ---- Few sessions left ----

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void HasFewSessionsLeft_AtOrBelowTheNumber_IsTrue(int left)
    {
        SmsAudience.HasFewSessionsLeft(WithSessionsLeft(left), Today, threshold: 2).ShouldBeTrue();
    }

    [Fact]
    public void HasFewSessionsLeft_AboveTheNumber_IsFalse()
    {
        SmsAudience.HasFewSessionsLeft(WithSessionsLeft(3), Today, threshold: 2).ShouldBeFalse();
    }

    [Fact]
    public void HasFewSessionsLeft_UsedUp_IsFalse()
    {
        SmsAudience.HasFewSessionsLeft(WithSessionsLeft(0), Today, threshold: 2).ShouldBeFalse();
    }

    [Fact]
    public void HasFewSessionsLeft_Frozen_IsFalse()
    {
        var subscription = WithSessionsLeft(1);
        subscription.Freeze(Today, maxFreezeDays: 30).IsSuccess.ShouldBeTrue();

        SmsAudience.HasFewSessionsLeft(subscription, Today, threshold: 2).ShouldBeFalse();
    }

    [Fact]
    public void HasFewSessionsLeft_SingleVisit_IsFalse()
    {
        var visit = Subscription.CreateSingleVisit(MemberId, 1m, Today).Value;

        SmsAudience.HasFewSessionsLeft(visit, Today, threshold: 10).ShouldBeFalse();
    }

    [Fact]
    public void HasFewSessionsLeft_FreePlan_IsFalse()
    {
        var free = FreeEndingIn(20);
        for (var i = 0; i < Sessions - 1; i++)
        {
            free.ConsumeSession(Today).IsSuccess.ShouldBeTrue();
        }

        SmsAudience.HasFewSessionsLeft(free, Today, threshold: 2).ShouldBeFalse();
    }

    // ---- Birthday ----

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void BirthdayToGreet_WithinTheDaysAhead_IsThatBirthday(int daysAhead)
    {
        var birthday = Today.AddDays(daysAhead);
        var (_, month, day) = JalaliCalendar.Parts(birthday);

        SmsAudience.BirthdayToGreet(BornOn(month, day), Today, daysBefore: 3).ShouldBe(birthday);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void BirthdayToGreet_DayItself_IsNone(int daysBefore)
    {
        // Never on the day: the member hears of the free visit in time (task 10.8).
        SmsAudience.BirthdayToGreet(BornOn(7, 14), Today, daysBefore).ShouldBeNull();
    }

    [Fact]
    public void BirthdayToGreet_ADayAfterTheWindow_IsNone()
    {
        SmsAudience.BirthdayToGreet(BornOn(7, 18), Today, daysBefore: 3).ShouldBeNull();
    }

    [Fact]
    public void BirthdayToGreet_Yesterday_IsNone()
    {
        SmsAudience.BirthdayToGreet(BornOn(7, 13), Today, daysBefore: 7).ShouldBeNull();
    }

    [Fact]
    public void BirthdayToGreet_BornOn30EsfandInAYearWithout_Is29Esfand()
    {
        var born = JalaliCalendar.ToDate(1379, 12, 30);
        var today = JalaliCalendar.ToDate(1404, 12, 28);

        SmsAudience.BirthdayToGreet(born, today, daysBefore: 1).ShouldBe(JalaliCalendar.ToDate(1404, 12, 29));
    }

    [Fact]
    public void BirthdayToGreet_FarvardinSeenFromEsfand_IsNextYearsBirthday()
    {
        var today = JalaliCalendar.ToDate(1404, 12, 28);

        SmsAudience.BirthdayToGreet(JalaliCalendar.ToDate(1370, 1, 1), today, daysBefore: 7)
            .ShouldBe(JalaliCalendar.ToDate(1405, 1, 1));
    }

    [Fact]
    public void BirthdayToGreet_BornToday_IsNone()
    {
        SmsAudience.BirthdayToGreet(Today, Today, daysBefore: 7).ShouldBeNull();
    }

    [Fact]
    public void HoldsPlanForBirthday_ActivePlan_IsTrue()
    {
        SmsAudience.HoldsPlanForBirthday(WithSessionsLeft(3), Today).ShouldBeTrue();
    }

    [Fact]
    public void HoldsPlanForBirthday_Frozen_IsTrue()
    {
        var subscription = WithSessionsLeft(3);
        subscription.Freeze(Today, maxFreezeDays: 30).IsSuccess.ShouldBeTrue();

        SmsAudience.HoldsPlanForBirthday(subscription, Today).ShouldBeTrue();
    }

    [Fact]
    public void HoldsPlanForBirthday_BoughtForLater_IsTrue()
    {
        var queued = Subscription.CreateMembership(MemberId, Sessions, 1m, Today.AddDays(5)).Value;

        SmsAudience.HoldsPlanForBirthday(queued, Today).ShouldBeTrue();
    }

    [Fact]
    public void HoldsPlanForBirthday_UsedUp_IsFalse()
    {
        SmsAudience.HoldsPlanForBirthday(WithSessionsLeft(0), Today).ShouldBeFalse();
    }

    [Fact]
    public void HoldsPlanForBirthday_Ended_IsFalse()
    {
        SmsAudience.HoldsPlanForBirthday(EndingIn(-1), Today).ShouldBeFalse();
    }

    [Fact]
    public void HoldsPlanForBirthday_Cancelled_IsFalse()
    {
        var subscription = EndingIn(10);
        subscription.Cancel("اشتباه ثبت شد", Today, Now).IsSuccess.ShouldBeTrue();

        SmsAudience.HoldsPlanForBirthday(subscription, Today).ShouldBeFalse();
    }

    [Fact]
    public void HoldsPlanForBirthday_SingleVisit_IsFalse()
    {
        var visit = Subscription.CreateSingleVisit(MemberId, 1m, Today).Value;

        SmsAudience.HoldsPlanForBirthday(visit, Today).ShouldBeFalse();
    }

    // ---- Cheques and instalments ----

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void IsComingDue_PendingWithinTheDays_IsTrue(int daysAway)
    {
        SmsAudience.IsComingDue(Cheque(Today.AddDays(daysAway)), Today, daysBefore: 3).ShouldBeTrue();
    }

    [Fact]
    public void IsComingDue_ADayAfterTheWindow_IsFalse()
    {
        SmsAudience.IsComingDue(Cheque(Today.AddDays(4)), Today, daysBefore: 3).ShouldBeFalse();
    }

    [Fact]
    public void IsComingDue_PastItsDate_IsFalse()
    {
        SmsAudience.IsComingDue(Cheque(Today.AddDays(-1)), Today, daysBefore: 3).ShouldBeFalse();
    }

    [Fact]
    public void IsComingDue_Paid_IsFalse()
    {
        var installment = Payable.Register(
            PayableKind.Installment, 1_000_000m, Today.AddDays(2), "بانک", "وام", ExpenseCategory.CafePurchasingId, 1, 12, UserId).Value;
        installment.MarkPaid(Today, Now, UserId).IsSuccess.ShouldBeTrue();

        SmsAudience.IsComingDue(installment, Today, daysBefore: 3).ShouldBeFalse();
    }

    [Fact]
    public void IsComingDue_Cancelled_IsFalse()
    {
        var cheque = Cheque(Today.AddDays(2));
        cheque.Cancel("باطل شد", Now, UserId).IsSuccess.ShouldBeTrue();

        SmsAudience.IsComingDue(cheque, Today, daysBefore: 3).ShouldBeFalse();
    }

    // ---- The subscription receipt (task 10.9) ----

    [Theory]
    [InlineData(10, 10)]
    [InlineData(4, 4)]
    public void EarnsReceipt_PaymentClearsWhatWasOwed_IsTrue(int owedBefore, int amount)
    {
        SmsAudience.EarnsReceipt(EndingIn(20), owedBefore, amount).ShouldBeTrue();
    }

    [Fact]
    public void EarnsReceipt_PartPayment_IsFalse()
    {
        SmsAudience.EarnsReceipt(EndingIn(20), owedBefore: 10m, amount: 6m).ShouldBeFalse();
    }

    [Fact]
    public void EarnsReceipt_NothingWasOwed_IsFalse()
    {
        SmsAudience.EarnsReceipt(EndingIn(20), owedBefore: 0m, amount: 0m).ShouldBeFalse();
    }

    [Fact]
    public void EarnsReceipt_SingleVisit_IsFalse()
    {
        var visit = Subscription.CreateSingleVisit(MemberId, 150_000m, Today).Value;

        SmsAudience.EarnsReceipt(visit, owedBefore: 150_000m, amount: 150_000m).ShouldBeFalse();
    }

    [Fact]
    public void EarnsReceipt_FreePlan_IsFalse()
    {
        var free = Subscription.CreateMembership(MemberId, Sessions, 0m, Today).Value;

        SmsAudience.EarnsReceipt(free, owedBefore: 0m, amount: 0m).ShouldBeFalse();
    }

    [Fact]
    public void ReceiptStillDue_FullyPaidPlan_IsTrue()
    {
        SmsAudience.ReceiptStillDue(EndingIn(20), netPaid: Sessions).ShouldBeTrue();
    }

    [Fact]
    public void ReceiptStillDue_Cancelled_IsFalse()
    {
        var subscription = EndingIn(20);
        subscription.Cancel("اشتباه ثبت شد", Today, Now).IsSuccess.ShouldBeTrue();

        SmsAudience.ReceiptStillDue(subscription, netPaid: Sessions).ShouldBeFalse();
    }

    [Fact]
    public void ReceiptStillDue_NotFullyPaid_IsFalse()
    {
        SmsAudience.ReceiptStillDue(EndingIn(20), netPaid: Sessions - 1).ShouldBeFalse();
    }

    [Fact]
    public void IsQueuedBehindAnother_StartsTheDayAfterALivePlanEnds_IsTrue()
    {
        var current = EndingIn(5);
        var queued = Subscription.CreateMembership(MemberId, Sessions, 1m, current.EndDate.AddDays(1)).Value;

        SmsAudience.IsQueuedBehindAnother(queued, [current, queued], Today).ShouldBeTrue();
    }

    [Fact]
    public void IsQueuedBehindAnother_StartsToday_IsFalse()
    {
        var plan = EndingIn(Days - 1);

        SmsAudience.IsQueuedBehindAnother(plan, [EndingIn(-1), plan], Today).ShouldBeFalse();
    }

    [Fact]
    public void IsQueuedBehindAnother_PlanBeforeItCancelled_IsFalse()
    {
        // Its dates no longer move: nothing is before it (§4).
        var current = EndingIn(5);
        current.Cancel("اشتباه ثبت شد", Today, Now).IsSuccess.ShouldBeTrue();
        var queued = Subscription.CreateMembership(MemberId, Sessions, 1m, current.EndDate.AddDays(1)).Value;

        SmsAudience.IsQueuedBehindAnother(queued, [current], Today).ShouldBeFalse();
    }

    [Fact]
    public void IsQueuedBehindAnother_OnlyASingleVisitBeforeIt_IsFalse()
    {
        var visit = Subscription.CreateSingleVisit(MemberId, 1m, Today).Value;
        var upcoming = Subscription.CreateMembership(MemberId, Sessions, 1m, Today.AddDays(1)).Value;

        SmsAudience.IsQueuedBehindAnother(upcoming, [visit], Today).ShouldBeFalse();
    }

    // ---- Welcome (task 10.10) ----

    [Fact]
    public void IsFirstPlan_NoOtherPlan_IsTrue()
    {
        var plan = SoldAt(EndingIn(20), 0);

        SmsAudience.IsFirstPlan(plan, [plan]).ShouldBeTrue();
    }

    [Fact]
    public void IsFirstPlan_APlanSoldBefore_IsFalse()
    {
        var earlier = SoldAt(EndingIn(5), 0);
        var plan = SoldAt(Subscription.CreateMembership(MemberId, Sessions, 1m, earlier.EndDate.AddDays(1)).Value, 1);

        SmsAudience.IsFirstPlan(plan, [earlier, plan]).ShouldBeFalse();
    }

    [Fact]
    public void IsFirstPlan_APlanSoldAfter_IsStillTrue()
    {
        var plan = SoldAt(EndingIn(5), 0);
        var later = SoldAt(Subscription.CreateMembership(MemberId, Sessions, 1m, plan.EndDate.AddDays(1)).Value, 1);

        SmsAudience.IsFirstPlan(plan, [plan, later]).ShouldBeTrue();
    }

    [Fact]
    public void IsFirstPlan_TwoSoldAtTheSameMoment_ExactlyOneIsFirst()
    {
        var one = SoldAt(EndingIn(5), 0);
        var other = SoldAt(Subscription.CreateMembership(MemberId, Sessions, 1m, one.EndDate.AddDays(1)).Value, 0);

        (SmsAudience.IsFirstPlan(one, [other]) ^ SmsAudience.IsFirstPlan(other, [one])).ShouldBeTrue();
    }

    [Fact]
    public void IsFirstPlan_OnlyACancelledPlanBefore_IsTrue()
    {
        var cancelled = SoldAt(EndingIn(5), 0);
        cancelled.Cancel("اشتباه ثبت شد", Today, Now).IsSuccess.ShouldBeTrue();
        var plan = SoldAt(EndingIn(20), 1);

        SmsAudience.IsFirstPlan(plan, [cancelled, plan]).ShouldBeTrue();
    }

    [Fact]
    public void IsFirstPlan_OnlySingleVisitsBefore_IsTrue()
    {
        var visit = SoldAt(Subscription.CreateSingleVisit(MemberId, 1m, Today).Value, 0);
        var plan = SoldAt(EndingIn(20), 1);

        SmsAudience.IsFirstPlan(plan, [visit, plan]).ShouldBeTrue();
    }

    [Fact]
    public void IsFirstPlan_SingleVisit_IsFalse()
    {
        var visit = SoldAt(Subscription.CreateSingleVisit(MemberId, 1m, Today).Value, 0);

        SmsAudience.IsFirstPlan(visit, [visit]).ShouldBeFalse();
    }

    [Fact]
    public void IsFirstPlan_Cancelled_IsFalse()
    {
        var plan = SoldAt(EndingIn(20), 0);
        plan.Cancel("اشتباه ثبت شد", Today, Now).IsSuccess.ShouldBeTrue();

        SmsAudience.IsFirstPlan(plan, [plan]).ShouldBeFalse();
    }

    [Fact]
    public void IsFirstPlan_PricedAtZero_IsTrue()
    {
        var free = SoldAt(Subscription.CreateMembership(MemberId, Sessions, 0m, Today).Value, 0);

        SmsAudience.IsFirstPlan(free, [free]).ShouldBeTrue();
    }

    [Fact]
    public void IsFirstPlan_FreePlan_IsTrue()
    {
        // §10 The welcome (task 6.5.39): a free plan earns the welcome like any first plan.
        var free = SoldAt(FreeEndingIn(20), 0);

        SmsAudience.IsFirstPlan(free, [free]).ShouldBeTrue();
    }

    [Fact]
    public void IsFirstPlan_PaidPlanAfterAFreeOne_IsFalse()
    {
        var free = SoldAt(FreeEndingIn(20), 0);
        var paid = SoldAt(Subscription.CreateMembership(MemberId, Sessions, 1m, free.EndDate.AddDays(1)).Value, 1);

        SmsAudience.IsFirstPlan(paid, [free, paid]).ShouldBeFalse();
    }

    // ---- The debt reminder (task 10.11) ----

    [Theory]
    [InlineData(29, false)]
    [InlineData(30, true)]
    [InlineData(45, true)]
    public void IsDebtReminderDue_OldestSaleAge_IsDueOnceItIsAtLeastTheDays(int daysOld, bool expected)
    {
        SmsAudience.IsDebtReminderDue(Debt(500_000m, daysOld), lastReminderAt: null, Today, daysAfter: 30, minAmount: 100_000m)
            .ShouldBe(expected);
    }

    [Fact]
    public void IsDebtReminderDue_OneDayAfterYesterdaysSale_IsDue()
    {
        SmsAudience.IsDebtReminderDue(Debt(5_000m, 1), lastReminderAt: null, Today, daysAfter: 1, minAmount: 1_000m)
            .ShouldBeTrue();
    }

    [Theory]
    [InlineData(99_999, false)]
    [InlineData(100_000, true)]
    public void IsDebtReminderDue_WholeDebtAgainstTheMinimum_IsDueFromTheMinimumUp(int owed, bool expected)
    {
        SmsAudience.IsDebtReminderDue(Debt(owed, 40), lastReminderAt: null, Today, daysAfter: 30, minAmount: 100_000m)
            .ShouldBe(expected);
    }

    [Fact]
    public void IsDebtReminderDue_NothingOwed_IsNotDue()
    {
        SmsAudience.IsDebtReminderDue(Debt(0m, 40), lastReminderAt: null, Today, daysAfter: 30, minAmount: 1_000m)
            .ShouldBeFalse();
    }

    [Fact]
    public void IsDebtReminderDue_RemindedAfterTheOldestSale_IsNotDueAgain()
    {
        var debt = Debt(500_000m, 40);

        SmsAudience.IsDebtReminderDue(debt, debt.OldestSoldAt.AddDays(30), Today, daysAfter: 30, minAmount: 100_000m)
            .ShouldBeFalse();
    }

    [Fact]
    public void IsDebtReminderDue_OldestSaleRecordedAfterTheLastReminder_IsDueAgain()
    {
        // Everything owed at the last reminder was paid; this debt began after it.
        var debt = Debt(300_000m, 35);

        SmsAudience.IsDebtReminderDue(debt, debt.OldestSoldAt.AddDays(-5), Today, daysAfter: 30, minAmount: 100_000m)
            .ShouldBeTrue();
    }

    // ---- The coaching period's last days (task 15.7n) ----

    [Theory]
    [InlineData(8, null)]
    [InlineData(7, 7)]
    [InlineData(3, 3)]
    [InlineData(1, 1)]
    public void CoachingDaysLeftToText_WithinTheLastDays_GivesTheRealDaysLeft(int daysLeft, int? expected)
    {
        // A 30-day period whose last day, counted as one, leaves daysLeft days.
        var period = PeriodEndingIn(daysLeft, days: 30);

        SmsAudience.CoachingDaysLeftToText(period, Today, daysBefore: 7).ShouldBe(expected);
    }

    [Fact]
    public void CoachingDaysLeftToText_LastDayWasYesterday_IsNull()
    {
        SmsAudience.CoachingDaysLeftToText(PeriodEndingIn(daysLeft: 0, days: 30), Today, daysBefore: 7).ShouldBeNull();
    }

    [Theory]
    [InlineData(7, null)]
    [InlineData(8, 7)]
    public void CoachingDaysLeftToText_LastPeriodOfTheDaysOrFewer_IsNull(int days, int? expected)
    {
        // Its last day leaves 7 days: a 7-day period began today, an 8-day one yesterday.
        var period = CoachingPeriod.Of(Guid.NewGuid(), Today.AddDays(7 - days), days);

        SmsAudience.CoachingDaysLeftToText(period, Today, daysBefore: 7).ShouldBe(expected);
    }

    [Fact]
    public void CoachingDaysLeftToText_ShortRenewalStartingTomorrow_IsNull()
    {
        // A 10-day renewal from tomorrow: 11 days left today, within 14, but the period is shorter than 14.
        var renewal = CoachingPeriod.Of(Guid.NewGuid(), Today.AddDays(1), 10);

        SmsAudience.CoachingDaysLeftToText(renewal, Today, daysBefore: 14).ShouldBeNull();
    }

    // ---- The absence SMS (task 10.12) ----

    [Theory]
    [InlineData(13, false)]
    [InlineData(14, true)]
    [InlineData(20, true)]
    public void IsAbsenceDue_DaysSinceTheLastVisit_IsDueOnceItIsAtLeastTheDays(int daysAway, bool expected)
    {
        SmsAudience.IsAbsenceDue(StartedDaysAgo(25), Today.AddDays(-daysAway), lastAbsentSince: null, Today, daysAway: 14)
            .ShouldBe(expected);
    }

    [Theory]
    [InlineData(13, false)]
    [InlineData(14, true)]
    public void IsAbsenceDue_NeverCameOnThePlan_CountsFromItsStart(int startedDaysAgo, bool expected)
    {
        SmsAudience.IsAbsenceDue(StartedDaysAgo(startedDaysAgo), lastVisitOn: null, lastAbsentSince: null, Today, daysAway: 14)
            .ShouldBe(expected);
    }

    [Fact]
    public void IsAbsenceDue_LastVisitBeforeThePlanStarted_CountsFromTheStart()
    {
        // Came on the old plan 40 days ago; this plan began 10 days ago and they have not come on it.
        SmsAudience.IsAbsenceDue(StartedDaysAgo(10), Today.AddDays(-40), lastAbsentSince: null, Today, daysAway: 14)
            .ShouldBeFalse();
    }

    [Fact]
    public void IsAbsenceDue_ThisAbsenceAlreadyTexted_IsNotDueAgain()
    {
        var lastVisit = Today.AddDays(-20);

        SmsAudience.IsAbsenceDue(StartedDaysAgo(28), lastVisit, lastAbsentSince: lastVisit, Today, daysAway: 14)
            .ShouldBeFalse();
    }

    [Fact]
    public void IsAbsenceDue_CameAgainAfterTheLastSms_IsDueForTheNewAbsence()
    {
        // Texted for an absence from 25 days ago; they came 15 days ago and stopped again.
        SmsAudience.IsAbsenceDue(StartedDaysAgo(28), Today.AddDays(-15), lastAbsentSince: Today.AddDays(-25), Today, daysAway: 14)
            .ShouldBeTrue();
    }

    [Fact]
    public void IsAbsenceDue_CancelledVisitBringsBackAnAbsenceTextedBefore_IsNotDue()
    {
        // The SMS was for an absence from 20 days ago; the visit since was cancelled, so the last
        // visit is 20 days ago again, and a later visit had been texted too.
        SmsAudience.IsAbsenceDue(StartedDaysAgo(28), Today.AddDays(-20), lastAbsentSince: Today.AddDays(-16), Today, daysAway: 14)
            .ShouldBeFalse();
    }

    [Fact]
    public void IsAbsenceDue_Frozen_IsFalse()
    {
        var plan = StartedDaysAgo(25);
        plan.Freeze(Today, maxFreezeDays: 30).IsSuccess.ShouldBeTrue();

        SmsAudience.IsAbsenceDue(plan, lastVisitOn: null, lastAbsentSince: null, Today, daysAway: 14).ShouldBeFalse();
    }

    [Fact]
    public void IsAbsenceDue_Queued_IsFalse()
    {
        var queued = Subscription.CreateMembership(MemberId, Sessions, 1m, Today.AddDays(1)).Value;

        SmsAudience.IsAbsenceDue(queued, Today.AddDays(-30), lastAbsentSince: null, Today, daysAway: 7).ShouldBeFalse();
    }

    [Fact]
    public void IsAbsenceDue_Ended_IsFalse()
    {
        SmsAudience.IsAbsenceDue(EndingIn(-1), lastVisitOn: null, lastAbsentSince: null, Today, daysAway: 7).ShouldBeFalse();
    }

    [Fact]
    public void IsAbsenceDue_Cancelled_IsFalse()
    {
        var plan = StartedDaysAgo(25);
        plan.Cancel("اشتباه ثبت شد", Today, Now).IsSuccess.ShouldBeTrue();

        SmsAudience.IsAbsenceDue(plan, lastVisitOn: null, lastAbsentSince: null, Today, daysAway: 14).ShouldBeFalse();
    }

    [Fact]
    public void IsAbsenceDue_UsedUp_IsFalse()
    {
        SmsAudience.IsAbsenceDue(WithSessionsLeft(0, daysLeft: 2), Today.AddDays(-20), lastAbsentSince: null, Today, daysAway: 7)
            .ShouldBeFalse();
    }

    [Fact]
    public void IsAbsenceDue_FreePlan_IsFalse()
    {
        // §4 Free plan (decided by the developer 1405/08/29): the free-plan guest gets no absence SMS.
        SmsAudience.IsAbsenceDue(FreeEndingIn(20), Today.AddDays(-30), lastAbsentSince: null, Today, daysAway: 7)
            .ShouldBeFalse();
    }

    [Fact]
    public void IsAbsenceDue_ThePaidPlanTheSameWay_IsTrue()
    {
        SmsAudience.IsAbsenceDue(EndingIn(20), Today.AddDays(-30), lastAbsentSince: null, Today, daysAway: 7)
            .ShouldBeTrue();
    }

    // ---- The welcome back (task 10.20) ----

    [Fact]
    public void EarnsWelcomeBack_FirstVisitAfterTheAbsenceSmsOnAFreePlan_IsFalse()
    {
        // §4 Free plan (decided by the developer 1405/08/29), even when the absence SMS went on a paid plan.
        var visit = Now.AddDays(3);

        SmsAudience.EarnsWelcomeBack(NotificationStatus.Sent, SmsDelivery.Delivered, Now, visit, visitCancelled: false, firstVisitSinceAt: visit, visitOnFreePlan: true)
            .ShouldBeFalse();
    }

    [Fact]
    public void EarnsWelcomeBack_FirstVisitAfterTheAbsenceSms_IsTrue()
    {
        var visit = Now.AddDays(3);

        SmsAudience.EarnsWelcomeBack(NotificationStatus.Sent, SmsDelivery.Delivered, Now, visit, visitCancelled: false, firstVisitSinceAt: visit, visitOnFreePlan: false)
            .ShouldBeTrue();
    }

    [Fact]
    public void EarnsWelcomeBack_ManyWeeksLater_IsStillTrue()
    {
        var visit = Now.AddDays(60);

        SmsAudience.EarnsWelcomeBack(NotificationStatus.Sent, SmsDelivery.Delivered, Now, visit, visitCancelled: false, firstVisitSinceAt: visit, visitOnFreePlan: false)
            .ShouldBeTrue();
    }

    [Fact]
    public void EarnsWelcomeBack_DeliveryNotReportedYet_IsTrue()
    {
        var visit = Now.AddHours(2);

        SmsAudience.EarnsWelcomeBack(NotificationStatus.Sent, absenceDelivery: null, Now, visit, visitCancelled: false, firstVisitSinceAt: visit, visitOnFreePlan: false)
            .ShouldBeTrue();
    }

    [Fact]
    public void EarnsWelcomeBack_CameOnceAlreadySinceTheSms_IsFalse()
    {
        // The member came on day 2, before the release, and comes again on day 9.
        var visit = Now.AddDays(9);

        SmsAudience.EarnsWelcomeBack(NotificationStatus.Sent, SmsDelivery.Delivered, Now, visit, visitCancelled: false, firstVisitSinceAt: Now.AddDays(2), visitOnFreePlan: false)
            .ShouldBeFalse();
    }

    [Fact]
    public void EarnsWelcomeBack_VisitCancelled_IsFalse()
    {
        var visit = Now.AddDays(3);

        SmsAudience.EarnsWelcomeBack(NotificationStatus.Sent, SmsDelivery.Delivered, Now, visit, visitCancelled: true, firstVisitSinceAt: visit, visitOnFreePlan: false)
            .ShouldBeFalse();
    }

    [Fact]
    public void EarnsWelcomeBack_VisitBeforeTheSms_IsFalse()
    {
        var visit = Now.AddHours(-1);

        SmsAudience.EarnsWelcomeBack(NotificationStatus.Sent, SmsDelivery.Delivered, Now, visit, visitCancelled: false, firstVisitSinceAt: visit, visitOnFreePlan: false)
            .ShouldBeFalse();
    }

    [Theory]
    [InlineData(NotificationStatus.Failed, null)]
    [InlineData(NotificationStatus.Unknown, null)]
    [InlineData(NotificationStatus.Pending, null)]
    [InlineData(NotificationStatus.Sent, SmsDelivery.Cancelled)]
    [InlineData(NotificationStatus.Sent, SmsDelivery.BlockedByReceiver)]
    public void EarnsWelcomeBack_AbsenceSmsNeverReachedThePhone_IsFalse(NotificationStatus status, SmsDelivery? delivery)
    {
        var visit = Now.AddDays(3);

        SmsAudience.EarnsWelcomeBack(status, delivery, Now, visit, visitCancelled: false, firstVisitSinceAt: visit, visitOnFreePlan: false)
            .ShouldBeFalse();
    }

    [Fact]
    public void EarnsWelcomeBack_AbsenceSmsNotSentYet_IsFalse()
    {
        var visit = Now.AddDays(3);

        SmsAudience.EarnsWelcomeBack(NotificationStatus.Pending, null, absenceSentAt: null, visit, visitCancelled: false, firstVisitSinceAt: visit, visitOnFreePlan: false)
            .ShouldBeFalse();
    }

    // ---- The broadcast's group (task 10.13) ----

    [Fact]
    public void IsInBroadcastGroup_ActiveMembers_TakesEveryActiveMemberWithOrWithoutAPlan()
    {
        SmsAudience.IsInBroadcastGroup(BroadcastGroup.ActiveMembers, Guid.Empty, memberIsActive: true, [], Today).ShouldBeTrue();
    }

    [Theory]
    [InlineData(BroadcastAudience.ActiveMembers)]
    [InlineData(BroadcastAudience.MembersWithUsablePlan)]
    public void IsInBroadcastGroup_DeactivatedMember_IsInNoGroup(BroadcastAudience audience)
    {
        SmsAudience.IsInBroadcastGroup(BroadcastGroup.Create(audience).Value, Guid.Empty, memberIsActive: false, [StartedDaysAgo(3)], Today).ShouldBeFalse();
    }

    [Fact]
    public void IsInBroadcastGroup_PlanGroupWithAUsablePlan_IsIn()
    {
        SmsAudience.IsInBroadcastGroup(BroadcastGroup.MembersWithUsablePlan, Guid.Empty, true, [EndingIn(-5), StartedDaysAgo(3)], Today)
            .ShouldBeTrue();
    }

    [Fact]
    public void IsInBroadcastGroup_PlanGroupWithoutAPlan_IsOut()
    {
        SmsAudience.IsInBroadcastGroup(BroadcastGroup.MembersWithUsablePlan, Guid.Empty, true, [], Today).ShouldBeFalse();
    }

    [Fact]
    public void IsInBroadcastGroup_PlanGroupWithOnlyFrozenEndedQueuedOrUsedUpPlans_IsOut()
    {
        var frozen = StartedDaysAgo(5);
        frozen.Freeze(Today, maxFreezeDays: 30).IsSuccess.ShouldBeTrue();
        var queued = Subscription.CreateMembership(MemberId, Sessions, 1m, Today.AddDays(1)).Value;

        SmsAudience.IsInBroadcastGroup(
                BroadcastGroup.MembersWithUsablePlan, Guid.Empty, true, [frozen, queued, EndingIn(-1), WithSessionsLeft(0)], Today)
            .ShouldBeFalse();
    }

    [Fact]
    public void IsInBroadcastGroup_PlanGroupWithASingleVisitOnly_IsOut()
    {
        var visit = Subscription.CreateSingleVisit(MemberId, 1m, Today).Value;

        SmsAudience.IsInBroadcastGroup(BroadcastGroup.MembersWithUsablePlan, Guid.Empty, true, [visit], Today).ShouldBeFalse();
    }

    [Theory]
    [InlineData(-1, true)]
    [InlineData(-90, true)]
    [InlineData(-91, false)]
    [InlineData(0, false)]
    public void IsInBroadcastGroup_PlanEnded_CountsTheDaysSinceItsLastDay(int daysLeft, bool isIn) =>
        IsInPlanEnded(EndingIn(daysLeft)).ShouldBe(isIn);

    [Fact]
    public void IsInBroadcastGroup_PlanEndedWithAPlanAfterItOrNoneEver_IsOut()
    {
        var queued = Subscription.CreateMembership(MemberId, Sessions, 1m, Today.AddDays(1)).Value;
        var frozen = StartedDaysAgo(5);
        frozen.Freeze(Today, maxFreezeDays: 30).IsSuccess.ShouldBeTrue();

        IsInPlanEnded(EndingIn(-1), queued).ShouldBeFalse();
        IsInPlanEnded(EndingIn(-10), frozen).ShouldBeFalse();
        IsInPlanEnded().ShouldBeFalse();
        IsInPlanEnded(FreeEndingIn(-1)).ShouldBeFalse("nobody is reminded to renew a free plan (§4).");
    }

    [Fact]
    public void IsInBroadcastGroup_PlanEndedWithItsSessionsUsedUp_IsIn() =>
        IsInPlanEnded(WithSessionsLeft(0)).ShouldBeTrue();

    [Fact]
    public void IsInBroadcastGroup_OneMember_TakesThemAlone()
    {
        var group = BroadcastGroup.Create(BroadcastAudience.OneMember, memberId: MemberId).Value;

        SmsAudience.IsInBroadcastGroup(group, MemberId, memberIsActive: true, [], Today).ShouldBeTrue();
        SmsAudience.IsInBroadcastGroup(group, Guid.NewGuid(), memberIsActive: true, [], Today).ShouldBeFalse();
        SmsAudience.IsInBroadcastGroup(group, MemberId, memberIsActive: false, [], Today).ShouldBeFalse();
    }

    // ---- Helpers ----

    /// <summary>In «پلن تمام‌شده‌ها» of the last 90 days.</summary>
    private static bool IsInPlanEnded(params Subscription[] plans) =>
        SmsAudience.IsInBroadcastGroup(
            BroadcastGroup.Create(BroadcastAudience.PlanEnded, 90).Value, MemberId, memberIsActive: true, plans, Today);

    /// <summary>A 10-session, 30-day plan that began <paramref name="daysAgo"/> days before today.</summary>
    private static Subscription StartedDaysAgo(int daysAgo) =>
        Subscription.CreateMembership(MemberId, Sessions, 1m, Today.AddDays(-daysAgo)).Value;

    /// <summary>A debt whose oldest unpaid sale was recorded <paramref name="daysOld"/> days before today, at noon UTC.</summary>
    private static OpenDebt Debt(decimal owed, int daysOld)
    {
        var day = Today.AddDays(-daysOld);

        return new OpenDebt(owed, new DateTimeOffset(day.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero), day);
    }

    /// <summary>
    /// Stamps the moment it was saved, <paramref name="minutes"/> after <see cref="Now"/>, as the
    /// database interceptor does; the entity has no setter of its own for it.
    /// </summary>
    private static Subscription SoldAt(Subscription subscription, int minutes)
    {
        typeof(Entity).GetProperty(nameof(Entity.CreatedAt))!.SetValue(subscription, Now.AddMinutes(minutes));

        return subscription;
    }

    /// <summary>A plan of 10 sessions, none used, whose last day is <paramref name="daysLeft"/> days from today.</summary>
    private static Subscription EndingIn(int daysLeft) =>
        Subscription.CreateMembership(MemberId, Sessions, 1m, Today.AddDays(daysLeft - Days + 1)).Value;

    /// <summary>The same plan given free by the Owner (§4 <i>Free plan</i>).</summary>
    private static Subscription FreeEndingIn(int daysLeft) =>
        Subscription.CreateFreeMembership(MemberId, Sessions, "بستگان درجه یک", Today.AddDays(daysLeft - Days + 1)).Value;

    /// <summary>A plan started today with <paramref name="left"/> of its 10 sessions left.</summary>
    private static Subscription WithSessionsLeft(int left, int daysLeft = 20)
    {
        var subscription = EndingIn(daysLeft);
        for (var i = 0; i < Sessions - left; i++)
        {
            subscription.ConsumeSession(Today).IsSuccess.ShouldBeTrue();
        }

        return subscription;
    }

    /// <summary>A period of <paramref name="days"/> days whose last day leaves <paramref name="daysLeft"/> days, today counted.</summary>
    private static CoachingPeriod PeriodEndingIn(int daysLeft, int days) =>
        CoachingPeriod.Of(Guid.NewGuid(), Today.AddDays(daysLeft - days), days);

    private static DateOnly BornOn(int jalaliMonth, int jalaliDay) => JalaliCalendar.ToDate(1370, jalaliMonth, jalaliDay);

    private static Payable Cheque(DateOnly dueDate) =>
        Payable.Register(
            PayableKind.Cheque, 12_500_000m, dueDate, "فروشگاه", "تردمیل", ExpenseCategory.CafePurchasingId, null, null, UserId).Value;
}
