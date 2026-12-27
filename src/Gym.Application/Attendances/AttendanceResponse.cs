using System.Linq.Expressions;

using Gym.Application.ServiceCharges;
using Gym.Domain.Attendances;
using Gym.Domain.Lockers;

namespace Gym.Application.Attendances;

/// <param name="MemberId"><c>null</c> on a guest's visit (BUSINESS_RULES.md §7 <i>Guest visit</i>).</param>
/// <param name="SubscriptionId">
/// <c>null</c> on a guest's visit, which consumed no session, and on a cardio-only visit by a member
/// with no plan active or frozen (<paramref name="IsCardioOnly"/>).
/// </param>
/// <param name="GuestName">The guest's full name on a guest's visit; <c>null</c> on a member's.</param>
/// <param name="LockerId">
/// The locker the visit holds, or <c>null</c> when it holds a reserve place
/// (<paramref name="UsesReservePlace"/>) — or, for a visit closed before roadmap 6.5.5, when no
/// locker was free.
/// </param>
/// <param name="LockerNumber">Alongside <paramref name="LockerId"/>, so the front desk can show it without a second call.</param>
/// <param name="UsesReservePlace">
/// The visit holds one of the reserve places (BUSINESS_RULES.md §6). Said outright rather than left
/// for the screen to infer from a missing locker, which an old closed visit also has. The place's
/// own number is internal and never sent.
/// </param>
/// <param name="IsCardioOnly">
/// A member came in only for هوازی and no session was consumed (BUSINESS_RULES.md §7 <i>Cardio-only
/// visit</i>); <paramref name="SubscriptionId"/> is then the plan they held, if any. The visit cannot
/// be checked out until its هوازی amount is recorded.
/// </param>
/// <param name="IsBirthdayVisit">
/// The member's free visit on their birthday (BUSINESS_RULES.md §7 <i>Birthday visit</i>): no session
/// was consumed from <paramref name="SubscriptionId"/>. The desk is told so after check-in, and the
/// visit is marked «تولد» wherever it is listed.
/// </param>
/// <param name="CheckedOutAt"><c>null</c> while the visit is still open.</param>
/// <param name="CancelledAt"><c>null</c> unless the check-in was cancelled (BUSINESS_RULES.md §7).</param>
/// <param name="AutoClosedAt"><c>null</c> unless the nightly job closed this visit instead of the member checking out (BUSINESS_RULES.md §7 Auto-checkout).</param>
/// <param name="ServiceCharges">
/// The visit's non-voided charges (BUSINESS_RULES.md §7 <i>Gym services</i>) — today at most one,
/// for هوازی. Voided ones are left out: the screen shows what this visit costs, and a void is read
/// in the audit log rather than in the front desk's list. Attached by
/// <see cref="VisitServiceCharges"/> rather than projected, because the charge's payment status is
/// calculated in C# and EF Core cannot translate it into SQL.
/// </param>
/// <param name="MemberDebt">
/// What the member owed when they walked in (BUSINESS_RULES.md §5 <i>Member debt</i>, §7). Money
/// owed never blocks a check-in, so this is information for the front desk to mention: the visit
/// is already recorded by the time it is read. Filled in by check-in,
/// which is where the front desk needs it; the history and "currently inside" lists leave it
/// <c>0</c> and show the member's debt on their profile instead.
/// </param>
/// <param name="UnfrozenDays">
/// Set only by check-in, when coming in ended the member's freeze (BUSINESS_RULES.md §4
/// <i>Freeze</i>, roadmap 6.5.9): the days added to the plan's end, which may be <c>0</c> for a plan
/// frozen and unfrozen on the same day. <c>null</c> when nothing was unfrozen, so the desk is told
/// only when it happened.
/// </param>
/// <param name="PaidFromWallet">
/// Set only by check-in: what came off the member's wallet for something sold with it (§18
/// <i>By itself</i>), so the desk can tell them.
/// </param>
public sealed record AttendanceResponse(
    Guid Id,
    Guid? MemberId,
    Guid? SubscriptionId,
    string? GuestName,
    Guid? LockerId,
    int? LockerNumber,
    bool UsesReservePlace,
    bool IsCardioOnly,
    bool IsBirthdayVisit,
    DateTimeOffset CheckedInAt,
    DateTimeOffset? CheckedOutAt,
    DateTimeOffset? CancelledAt,
    DateTimeOffset? AutoClosedAt,
    DateTimeOffset CreatedAt,
    IReadOnlyList<ServiceChargeResponse> ServiceCharges,
    decimal MemberDebt = 0,
    int? UnfrozenDays = null,
    decimal PaidFromWallet = 0)
{
    /// <summary>
    /// The same mapping as <see cref="From"/>, as an expression EF Core translates to SQL. Takes
    /// the lockers as a queryable, not <c>IAppDbContext</c> directly, the same shape as
    /// <c>LockerResponse.Projection</c>, so the caller controls what "lockers" means once.
    /// </summary>
    public static Expression<Func<Attendance, AttendanceResponse>> Projection(IQueryable<Locker> lockers) =>
        attendance => new AttendanceResponse(
            attendance.Id,
            attendance.MemberId,
            attendance.SubscriptionId,
            attendance.GuestName,
            attendance.LockerId,
            lockers.Where(l => l.Id == attendance.LockerId).Select(l => (int?)l.Number).FirstOrDefault(),
            attendance.ReserveSlot != null,
            attendance.IsCardioOnly,
            attendance.BirthdayYear != null,
            attendance.CheckedInAt,
            attendance.CheckedOutAt,
            attendance.CancelledAt,
            attendance.AutoClosedAt,
            attendance.CreatedAt,
            new List<ServiceChargeResponse>());

    public static AttendanceResponse From(
        Attendance attendance,
        int? lockerNumber,
        IReadOnlyList<ServiceChargeResponse>? serviceCharges = null,
        decimal memberDebt = 0)
    {
        ArgumentNullException.ThrowIfNull(attendance);

        return new AttendanceResponse(
            attendance.Id,
            attendance.MemberId,
            attendance.SubscriptionId,
            attendance.GuestName,
            attendance.LockerId,
            lockerNumber,
            attendance.UsesReservePlace,
            attendance.IsCardioOnly,
            attendance.IsBirthdayVisit,
            attendance.CheckedInAt,
            attendance.CheckedOutAt,
            attendance.CancelledAt,
            attendance.AutoClosedAt,
            attendance.CreatedAt,
            serviceCharges ?? [],
            memberDebt);
    }
}
