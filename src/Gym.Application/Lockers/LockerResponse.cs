using System.Linq.Expressions;

using Gym.Domain.Attendances;
using Gym.Domain.Lockers;
using Gym.Domain.Members;
using Gym.Domain.Subscriptions;

namespace Gym.Application.Lockers;

/// <summary>
/// Who an open attendance holds this locker for: a member, or a guest by name (BUSINESS_RULES.md §7
/// <i>Guest visit</i>). <c>null</c> as a whole when the locker is free.
/// </summary>
public sealed record LockerHolder(
    Guid? MemberId, string? FullName, string? GuestName, bool IsCardioOnly, bool IsSingleVisit, bool IsFreePlan);

/// <param name="OccupiedByMemberId">
/// Whoever the open attendance against this locker belongs to, or <c>null</c> when nobody holds
/// it or a guest does. Derived, never stored (BUSINESS_RULES.md §6), for the same reason occupancy
/// is: the open attendance already says it, and a second copy could disagree with it.
/// </param>
/// <param name="OccupiedByGuestName">
/// The guest's name when a guest holds the locker (§6, §7 <i>Guest visit</i>): the map draws the
/// door in the guest colour and writes the name on it. <c>null</c> otherwise.
/// </param>
/// <param name="OccupiedOnCardioOnly">
/// The member holding the locker came in only for هوازی (§7 <i>Cardio-only visit</i>): the map draws
/// the door in the cardio colour. <c>false</c> for a free locker and a guest's.
/// </param>
/// <param name="OccupiedOnSingleVisit">
/// The member holding the locker came in on a single visit (تک‌جلسه, §4): the map draws the door in
/// the single visit's colour (§6). <c>false</c> for a free locker, a guest's and a cardio-only visit,
/// which keeps its yellow.
/// </param>
/// <param name="OccupiedOnFreePlan">
/// The member holding the locker came in on a free plan (§4 <i>Free plan</i>): the map puts a star
/// in the door's top-left corner, beside «بدهکار» (§6). Information only, so it goes with any
/// colour, a cardio-only visit's yellow included. <c>false</c> for a free locker and a guest's.
/// </param>
/// <param name="Version">Sent back with a status change, so a stale request is refused.</param>
/// <param name="HolderDebt">
/// What the holder still owes, so the map can mark their door "بدهکار" (§6): a member's whole debt
/// (§5 <i>Member debt</i>), or for a guest what the visit's purchases still owe. <c>0</c> for a
/// free locker. Computed only by <see cref="ListLockers.ListLockersHandler"/>, the map's one read;
/// every other path leaves it <c>0</c>, the way <see cref="Members.MemberResponse.Debt"/> is
/// filled only by the member list.
/// </param>
public sealed record LockerResponse(
    Guid Id,
    int Number,
    bool IsOutOfService,
    Guid? OccupiedByMemberId,
    string? OccupiedByMemberFullName,
    string? OccupiedByGuestName,
    bool OccupiedOnCardioOnly,
    bool OccupiedOnSingleVisit,
    bool OccupiedOnFreePlan,
    uint Version,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt,
    decimal HolderDebt = 0)
{
    /// <summary>
    /// A locker is occupied exactly when somebody holds it, a member or a guest, so this is read off
    /// the holder rather than carried beside it, where the two could drift apart.
    /// </summary>
    public bool IsOccupied => OccupiedByMemberId is not null || OccupiedByGuestName is not null;

    /// <summary>
    /// The same mapping as <see cref="From"/>, as an expression EF Core translates to SQL. Takes
    /// the open attendances as a queryable, not <c>IAppDbContext</c> directly, so the caller
    /// decides "open" once (<c>CheckedOutAt == null</c>) and this only correlates it by locker.
    /// The members and subscriptions are correlated the same way, in the one query, rather than per row.
    /// </summary>
    public static Expression<Func<Locker, LockerResponse>> Projection(
        IQueryable<Attendance> openAttendances, IQueryable<Member> members, IQueryable<Subscription> subscriptions) =>
        locker => new LockerResponse(
            locker.Id,
            locker.Number,
            locker.IsOutOfService,
            openAttendances
                .Where(a => a.LockerId == locker.Id)
                .Select(a => a.MemberId)
                .FirstOrDefault(),
            openAttendances
                .Where(a => a.LockerId == locker.Id)
                .SelectMany(a => members.Where(m => m.Id == a.MemberId).Select(m => m.FullName))
                .FirstOrDefault(),
            openAttendances
                .Where(a => a.LockerId == locker.Id)
                .Select(a => a.GuestName)
                .FirstOrDefault(),
            openAttendances.Any(a => a.LockerId == locker.Id && a.IsCardioOnly),
            openAttendances.Any(a => a.LockerId == locker.Id
                && !a.IsCardioOnly
                && subscriptions.Any(s => s.Id == a.SubscriptionId && s.IsSingleSession)),
            openAttendances.Any(a => a.LockerId == locker.Id
                && subscriptions.Any(s => s.Id == a.SubscriptionId && s.IsFree)),
            locker.Version,
            locker.CreatedAt,
            locker.UpdatedAt,
            // An expression tree cannot leave an optional argument out; the list fills it in after.
            0m);

    public static LockerResponse From(Locker locker, LockerHolder? holder)
    {
        ArgumentNullException.ThrowIfNull(locker);

        return new LockerResponse(
            locker.Id,
            locker.Number,
            locker.IsOutOfService,
            holder?.MemberId,
            holder?.FullName,
            holder?.GuestName,
            holder?.IsCardioOnly ?? false,
            holder?.IsSingleVisit ?? false,
            holder?.IsFreePlan ?? false,
            locker.Version,
            locker.CreatedAt,
            locker.UpdatedAt);
    }
}
