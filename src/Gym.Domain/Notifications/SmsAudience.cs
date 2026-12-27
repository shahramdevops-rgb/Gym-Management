using Gym.Domain.Attendances;
using Gym.Domain.Coaching;
using Gym.Domain.Common;
using Gym.Domain.Payables;
using Gym.Domain.Subscriptions;

namespace Gym.Domain.Notifications;

/// <summary>
/// Who is due which SMS today (BUSINESS_RULES.md §10 <i>The four kinds</i>), one rule per kind.
/// </summary>
/// <remarks>
/// <para>
/// <b>The rules, not the search.</b> The daily run asks the database for the likely ones and then
/// asks these methods, so each rule is written, and unit tested, once. Two conditions need other
/// rows and stay in the run's query: the member is not deactivated, and has not already bought the
/// next subscription.
/// </para>
/// <para>
/// <b>Each is a window, not a single day.</b> "At most N days away, today included" catches someone
/// a missed run left out, a subscription sold a few days before its end, and the people a larger
/// number brings in. The unique indexes keep that from sending anything twice.
/// </para>
/// </remarks>
public static class SmsAudience
{
    /// <summary>
    /// An active subscription (not frozen, not queued, not used up) ending within
    /// <paramref name="daysBefore"/> days, today included. A single visit never gets one, nor a free
    /// plan: the message invites a paid renewal (§4 <i>Free plan</i>, task 6.5.39).
    /// </summary>
    public static bool IsRunningOut(Subscription subscription, DateOnly today, int daysBefore)
    {
        ArgumentNullException.ThrowIfNull(subscription);

        return IsActivePlan(subscription, today)
            && !subscription.IsFree
            && subscription.EndDate.DayNumber - today.DayNumber <= daysBefore;
    }

    /// <summary>
    /// An active subscription with at most <paramref name="threshold"/> sessions left. A single visit
    /// never gets one, nor a free plan, for the same reason as <see cref="IsRunningOut"/>.
    /// </summary>
    public static bool HasFewSessionsLeft(Subscription subscription, DateOnly today, int threshold)
    {
        ArgumentNullException.ThrowIfNull(subscription);

        return IsActivePlan(subscription, today)
            && !subscription.IsFree
            && subscription.RemainingSessions <= threshold;
    }

    /// <summary>
    /// The birthday to greet today, or <c>null</c>: a birthday from tomorrow to
    /// <paramref name="daysBefore"/> days ahead, never the day itself, so the member hears of the free
    /// visit in time (task 10.8; the settings allow 1 to 7). The birthday's Jalali year is the year of
    /// the message: one per member and year.
    /// </summary>
    public static DateOnly? BirthdayToGreet(DateOnly birthDate, DateOnly today, int daysBefore)
    {
        var birthday = JalaliCalendar.NextBirthday(birthDate, today);

        // The day someone was born is not a birthday: the first one is a year later.
        if (birthday <= birthDate)
        {
            return null;
        }

        var daysAway = birthday.DayNumber - today.DayNumber;

        return daysAway >= 1 && daysAway <= daysBefore ? birthday : null;
    }

    /// <summary>
    /// A plan that earns the birthday SMS (§10, task 10.8): a membership, not a single visit, that is
    /// active, frozen or bought for later on the day the message is written. One used up, ended or
    /// cancelled does not count. Whether the member is active is the run's question.
    /// </summary>
    public static bool HoldsPlanForBirthday(Subscription subscription, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(subscription);

        return !subscription.IsSingleSession
            && subscription.GetStatus(today) is SubscriptionStatus.Active or SubscriptionStatus.Frozen or SubscriptionStatus.Upcoming;
    }

    /// <summary>
    /// A pending cheque or instalment dated from today to <paramref name="daysBefore"/> days ahead.
    /// One past its date is left to the header alert: a reminder after the day reminds of nothing.
    /// </summary>
    public static bool IsComingDue(Payable payable, DateOnly today, int daysBefore)
    {
        ArgumentNullException.ThrowIfNull(payable);

        var daysAway = payable.DueDate.DayNumber - today.DayNumber;

        return payable.PaidAt is null
            && payable.CancelledAt is null
            && daysAway >= 0
            && daysAway <= daysBefore;
    }

    /// <summary>
    /// Whether a payment earns the receipt (§10 <i>The subscription receipt</i>, task 10.9): it is
    /// the one that clears what was still owed on a plan, so its net paid reaches the price. A
    /// single visit and a free plan never earn one, and a payment on a plan already paid cannot
    /// exist (§5: no overpayment).
    /// </summary>
    /// <param name="owedBefore">What was still owed on it just before this payment.</param>
    /// <param name="amount">This payment.</param>
    public static bool EarnsReceipt(Subscription subscription, decimal owedBefore, decimal amount)
    {
        ArgumentNullException.ThrowIfNull(subscription);

        return !subscription.IsSingleSession
            && subscription.Price > 0m
            && owedBefore > 0m
            && amount >= owedBefore;
    }

    /// <summary>
    /// Whether a receipt asked for earlier is still to be sent: the plan is not cancelled and still
    /// fully paid. Whether the member is active is the sender's question.
    /// </summary>
    public static bool ReceiptStillDue(Subscription subscription, decimal netPaid)
    {
        ArgumentNullException.ThrowIfNull(subscription);

        return !subscription.IsSingleSession
            && subscription.CancelledAt is null
            && subscription.Price > 0m
            && netPaid >= subscription.Price;
    }

    /// <summary>
    /// Whether a plan is the member's first (§10 <i>The welcome</i>, task 10.10): a membership, not
    /// cancelled, sold while the member had no other membership that is not cancelled. Only the
    /// plans sold before it count: a plan sold after the first does not make it any less the first.
    /// Single visits never count, either way.
    /// </summary>
    /// <remarks>
    /// "Sold before" is the moment it was saved, and the id when two share a moment, so of two plans
    /// exactly one is the first, even when both are asked about after both were saved.
    /// </remarks>
    /// <param name="others">The member's other subscriptions; the plan itself may be among them.</param>
    public static bool IsFirstPlan(Subscription plan, IEnumerable<Subscription> others)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(others);

        if (plan.IsSingleSession || plan.CancelledAt is not null)
        {
            return false;
        }

        return !others.Any(other =>
            other.Id != plan.Id
            && !other.IsSingleSession
            && other.CancelledAt is null
            && SoldBefore(other, plan));
    }

    /// <summary>
    /// A plan waiting in line behind another membership of the same member (§4): it has not started
    /// and a live membership ends the day before it starts, so its dates are only where it stands
    /// today. The same test as the member's history («بعد از پلن قبلی»).
    /// </summary>
    /// <param name="others">The member's other subscriptions; the plan itself may be among them.</param>
    public static bool IsQueuedBehindAnother(Subscription subscription, IEnumerable<Subscription> others, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(subscription);
        ArgumentNullException.ThrowIfNull(others);

        if (subscription.IsSingleSession || subscription.GetStatus(today) != SubscriptionStatus.Upcoming)
        {
            return false;
        }

        var dayBefore = subscription.StartDate.AddDays(-1);

        return others.Any(other =>
            other.Id != subscription.Id
            && !other.IsSingleSession
            && other.CancelledAt is null
            && other.EndDate == dayBefore);
    }

    /// <summary>
    /// Whether a member's debt earns a reminder today (§10 <i>The debt reminder</i>, task 10.11): at
    /// least <paramref name="minAmount"/> owed, the oldest unpaid sale at least
    /// <paramref name="daysAfter"/> days old, and no reminder written since that sale was recorded.
    /// </summary>
    /// <remarks>
    /// "Once per debt": a reminder written after the oldest unpaid sale already spoke of it. Only when
    /// everything owed at the last reminder has been paid is the oldest unpaid sale a newer one, and
    /// that debt earns its own. Whether the member is active does not matter for this kind.
    /// </remarks>
    /// <param name="lastReminderAt">When the member's latest debt reminder was written, whatever became of it; <c>null</c> for none.</param>
    public static bool IsDebtReminderDue(
        OpenDebt debt, DateTimeOffset? lastReminderAt, DateOnly today, int daysAfter, decimal minAmount)
    {
        ArgumentNullException.ThrowIfNull(debt);

        return debt.Owed > 0m
            && debt.Owed >= minAmount
            && today.DayNumber - debt.OldestSoldOn.DayNumber >= daysAfter
            && (lastReminderAt is not { } last || debt.OldestSoldAt > last);
    }

    /// <summary>
    /// Whether a member earns the absence SMS today (§10 <i>The absence SMS</i>, task 10.12): their
    /// plan is usable today (§4 <c>Active</c>: not a single visit, not frozen, not queued, not used
    /// up), they have been away at least <paramref name="daysAway"/> days (<see cref="Absence"/>),
    /// and this absence has had no SMS yet. Whether the member is active is the run's question. A free
    /// plan never earns one (§4 <i>Free plan</i>, decided by the developer 1405/08/29).
    /// </summary>
    /// <remarks>
    /// "Once per absence": an absence is named by the day it counts from. A visit, or a newer plan the
    /// member has not come on, starts a later one, which earns its own; a cancelled check-in that
    /// brings back an absence already texted brings no second SMS.
    /// </remarks>
    /// <param name="lastVisitOn">The gym's day of the member's last visit not cancelled; <c>null</c> for none.</param>
    /// <param name="lastAbsentSince">The day the member's latest absence SMS counted from, whatever became of it; <c>null</c> for none.</param>
    public static bool IsAbsenceDue(
        Subscription plan, DateOnly? lastVisitOn, DateOnly? lastAbsentSince, DateOnly today, int daysAway)
    {
        ArgumentNullException.ThrowIfNull(plan);

        var since = Absence.Since(lastVisitOn, plan.StartDate);

        return IsActivePlan(plan, today)
            && !plan.IsFree
            && today.DayNumber - since.DayNumber >= daysAway
            && (lastAbsentSince is not { } last || since > last);
    }

    /// <summary>
    /// Whether a member is in the broadcast's group (§10 <i>The broadcast</i>, tasks 10.13 and 17.10):
    /// every active one for <see cref="BroadcastAudience.ActiveMembers"/>; one holding a membership plan
    /// usable today, the plans the absence SMS looks at, for
    /// <see cref="BroadcastAudience.MembersWithUsablePlan"/>; one whose plan is over and who has none after
    /// it, as an announcement's group (§19), for <see cref="BroadcastAudience.PlanEnded"/>; and the chosen
    /// one for <see cref="BroadcastAudience.OneMember"/>. A deactivated member is in no group.
    /// </summary>
    /// <param name="plans">The member's subscriptions; only needed for the two groups about plans.</param>
    public static bool IsInBroadcastGroup(
        BroadcastGroup group, Guid memberId, bool memberIsActive, IEnumerable<Subscription> plans, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(plans);

        if (!memberIsActive)
        {
            return false;
        }

        return group.Audience switch
        {
            BroadcastAudience.ActiveMembers => true,
            BroadcastAudience.MembersWithUsablePlan => plans.Any(plan => IsActivePlan(plan, today)),
            BroadcastAudience.PlanEnded => SubscriptionSchedule.PlansOverSince(today, plans) is { } day
                && day >= today.AddDays(-group.EndedWithinDays!.Value),
            BroadcastAudience.OneMember => memberId == group.MemberId,
            _ => throw new ArgumentOutOfRangeException(nameof(group), group, "Unknown audience."),
        };
    }

    /// <summary>
    /// Whether a check-in earns the welcome back (§10 <i>The welcome back</i>, task 10.20): the
    /// member's latest absence SMS reached the phone (<see cref="AbsenceSmsEffect.Counts"/>), and this
    /// check-in, not cancelled, is the member's first visit after the moment it was sent, however
    /// late. Whether the member is active, and whether this absence had its welcome back already, are
    /// the caller's questions.
    /// </summary>
    /// <remarks>
    /// A member who came once after the message gets nothing on the next visit, even if that first
    /// visit was made before the kind existed: <paramref name="firstVisitSinceAt"/> is then the older
    /// visit, not this one.
    /// </remarks>
    /// <param name="absenceSentAt">When the absence SMS was sent (a resend's moment); <c>null</c> while it has not been.</param>
    /// <param name="visitAt">When the member checked in.</param>
    /// <param name="visitCancelled">Whether that check-in has been cancelled since.</param>
    /// <param name="firstVisitSinceAt">
    /// The moment of the member's first check-in after <paramref name="absenceSentAt"/> that is not
    /// cancelled (cardio-only counts); <c>null</c> for none.
    /// </param>
    /// <param name="visitOnFreePlan">
    /// Whether the check-in was made on a free plan (§4 <i>Free plan</i>): then it earns none (decided by
    /// the developer 1405/08/29), though it is still the first visit after the absence SMS.
    /// </param>
    public static bool EarnsWelcomeBack(
        NotificationStatus absenceStatus,
        SmsDelivery? absenceDelivery,
        DateTimeOffset? absenceSentAt,
        DateTimeOffset visitAt,
        bool visitCancelled,
        DateTimeOffset? firstVisitSinceAt,
        bool visitOnFreePlan) =>
        AbsenceSmsEffect.Counts(absenceStatus, absenceDelivery)
        && absenceSentAt is { } sentAt
        && !visitCancelled
        && !visitOnFreePlan
        && visitAt > sentAt
        && firstVisitSinceAt == visitAt;

    /// <summary>
    /// The coaching's days left today, or <c>null</c> when it earns no SMS of its last days (§15
    /// <i>The coaching period</i>, task 15.7n): from 1 to <paramref name="daysBefore"/> days left, its
    /// last day counting as one, as in the app. A missed run catches up the next day with the real
    /// days left. Whether the link is open, the member active, and this last day already texted are
    /// the run's questions.
    /// </summary>
    /// <remarks>
    /// <b>None for a last period of <paramref name="daysBefore"/> days or fewer</b>: it would come in
    /// its first days, as if the trainer had not just given them. The same rule leaves out a coaching
    /// already renewed past the window (its last day is further on) and a period that is over.
    /// </remarks>
    /// <param name="lastPeriod">The link's period that holds its last day: the one that ends latest.</param>
    public static int? CoachingDaysLeftToText(CoachingPeriod lastPeriod, DateOnly today, int daysBefore)
    {
        ArgumentNullException.ThrowIfNull(lastPeriod);

        var daysLeft = lastPeriod.EndsOn.DayNumber - today.DayNumber + 1;

        return daysLeft >= 1 && daysLeft <= daysBefore && lastPeriod.Days > daysBefore ? daysLeft : null;
    }

    private static bool SoldBefore(Subscription one, Subscription other) =>
        one.CreatedAt < other.CreatedAt
        || (one.CreatedAt == other.CreatedAt && one.Id.CompareTo(other.Id) < 0);

    private static bool IsActivePlan(Subscription subscription, DateOnly today) =>
        !subscription.IsSingleSession && subscription.GetStatus(today) == SubscriptionStatus.Active;
}
