using Gym.Domain.Announcements;
using Gym.Domain.Attendances;
using Gym.Domain.Audit;
using Gym.Domain.Auth;
using Gym.Domain.Bookings;
using Gym.Domain.Cafe;
using Gym.Domain.Coaching;
using Gym.Domain.Discounts;
using Gym.Domain.Expenses;
using Gym.Domain.Lockers;
using Gym.Domain.Members;
using Gym.Domain.Notifications;
using Gym.Domain.Payables;
using Gym.Domain.Payments;
using Gym.Domain.Pricing;
using Gym.Domain.ServiceCharges;
using Gym.Domain.Shop;
using Gym.Domain.SiteAuth;
using Gym.Domain.Subscriptions;
using Gym.Domain.Timetables;
using Gym.Domain.Trainers;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage;

namespace Gym.Application.Common;

/// <summary>
/// The Application layer's view of the database. Handlers depend on this, never on
/// <c>AppDbContext</c>, so the dependency arrow keeps pointing inward: Application declares
/// the contract and Infrastructure implements it.
/// </summary>
/// <remarks>
/// <para>
/// There are deliberately no repositories. A generic <c>IRepository&lt;T&gt;</c> would wrap a
/// component that is already a repository and a unit of work, and would have to re-expose
/// LINQ to stay useful. The price of skipping it is this interface: Application references
/// the EF Core abstractions (<see cref="DbSet{TEntity}"/>, <see cref="SaveChangesAsync"/>)
/// but no provider, so it still knows nothing about Postgres.
/// </para>
/// <para>
/// A <see cref="DbSet{TEntity}"/> property is added here by the task that introduces the
/// entity. The Identity tables are not here: Application reaches users through
/// <c>IUserAuthenticator</c> instead (ADR 0002).
/// </para>
/// </remarks>
public interface IAppDbContext
{
    DbSet<RefreshToken> RefreshTokens { get; }

    DbSet<TrustedDevice> TrustedDevices { get; }

    DbSet<Member> Members { get; }

    DbSet<PriceList> PriceLists { get; }

    DbSet<DiscountCode> DiscountCodes { get; }

    DbSet<Announcement> Announcements { get; }

    DbSet<SeenAnnouncement> SeenAnnouncements { get; }

    DbSet<Subscription> Subscriptions { get; }

    DbSet<Payment> Payments { get; }

    DbSet<OnlinePayment> OnlinePayments { get; }

    DbSet<OnlinePaymentItem> OnlinePaymentItems { get; }

    DbSet<OnlineRefund> OnlineRefunds { get; }
    DbSet<WalletSettings> WalletSettings { get; }

    DbSet<Locker> Lockers { get; }

    DbSet<Attendance> Attendances { get; }

    DbSet<LastEntrySchedule> LastEntrySchedules { get; }

    DbSet<ServiceCharge> ServiceCharges { get; }

    DbSet<ProductCategory> ProductCategories { get; }

    DbSet<Product> Products { get; }

    DbSet<CafeOrder> CafeOrders { get; }

    DbSet<CafeOrderItem> CafeOrderItems { get; }

    DbSet<ExpenseCategory> ExpenseCategories { get; }

    DbSet<Expense> Expenses { get; }

    DbSet<Payable> Payables { get; }

    DbSet<Notification> Notifications { get; }

    DbSet<SmsSettings> SmsSettings { get; }

    DbSet<SmsBroadcast> SmsBroadcasts { get; }

    DbSet<ShopSettings> ShopSettings { get; }

    DbSet<ShopCategory> ShopCategories { get; }

    DbSet<ShopProduct> ShopProducts { get; }

    /// <summary>For reading a photo by its id; photos change only through <see cref="ShopProduct"/>.</summary>
    DbSet<ShopPhoto> ShopPhotos { get; }

    DbSet<SignInCode> SignInCodes { get; }

    DbSet<SignInCodeSend> SignInCodeSends { get; }

    DbSet<SiteAccount> SiteAccounts { get; }

    DbSet<SiteRefreshToken> SiteRefreshTokens { get; }

    DbSet<Trainer> Trainers { get; }

    DbSet<TrainerRequest> TrainerRequests { get; }

    DbSet<TrainerLink> TrainerLinks { get; }

    DbSet<CoachingPeriod> CoachingPeriods { get; }

    DbSet<RenewalRequest> RenewalRequests { get; }

    DbSet<MonthlyTopStudent> MonthlyTopStudents { get; }

    DbSet<TopStudentsRun> TopStudentsRuns { get; }

    DbSet<WeekPattern> WeekPatterns { get; }

    DbSet<TimetableDay> TimetableDays { get; }

    DbSet<SessionNote> SessionNotes { get; }

    DbSet<FixedSchedule> FixedSchedules { get; }

    DbSet<SessionSkip> SessionSkips { get; }

    DbSet<SessionBooking> SessionBookings { get; }

    DbSet<LeaveRequest> LeaveRequests { get; }

    DbSet<ScheduleRequest> ScheduleRequests { get; }

    DbSet<SessionCancellation> SessionCancellations { get; }

    /// <summary>
    /// The audit log, for reading only (BUSINESS_RULES.md §11, task 11.1). A query, not a
    /// <see cref="DbSet{TEntity}"/>: only the audit interceptor writes it, so Application is given
    /// nothing it could add, change or delete with, and the rows come back untracked.
    /// </summary>
    IQueryable<AuditLog> AuditLogs { get; }

    /// <summary>
    /// Exposed for the rare handler that must recover from a failed save in the same request:
    /// after a <see cref="DbUpdateConcurrencyException"/> the tracked entities hold stale values,
    /// and <c>ChangeTracker.Clear()</c> discards them so fresh rows can be loaded.
    /// </summary>
    ChangeTracker ChangeTracker { get; }

    /// <summary>
    /// Locks one member's row until the current transaction ends, so use cases that change a
    /// member's subscriptions run one at a time for that member. The second waits, then reads
    /// what the first saved. Must be called inside <see cref="BeginTransactionAsync"/>.
    /// </summary>
    Task LockMemberAsync(Guid memberId, CancellationToken cancellationToken);

    /// <summary>
    /// Locks one discount code's row until the current transaction ends, so its uses are counted by one
    /// sale at a time (BUSINESS_RULES.md §3 <i>Discount codes</i>). Always taken after
    /// <see cref="LockMemberAsync"/>, never before. Letters nobody has made a code of lock nothing. Must
    /// be called inside <see cref="BeginTransactionAsync"/>.
    /// </summary>
    Task LockDiscountCodeAsync(string code, CancellationToken cancellationToken);

    /// <summary>
    /// Locks one visit's row until the current transaction ends. A guest's visit has no member row
    /// to lock, so this is what serializes its check-out against a cafe order or payment for it
    /// landing at the same moment (BUSINESS_RULES.md §7 <i>Guest visit</i>). Must be called inside
    /// <see cref="BeginTransactionAsync"/>.
    /// </summary>
    Task LockAttendanceAsync(Guid attendanceId, CancellationToken cancellationToken);

    /// <summary>
    /// Locks one phone number's sign-in until the current transaction ends, so the requests and
    /// checks of one phone's code run one at a time (BUSINESS_RULES.md §15). A lock on the number
    /// rather than a row: the first request for a phone has no row yet to lock. Must be called
    /// inside <see cref="BeginTransactionAsync"/>.
    /// </summary>
    Task LockPhoneAsync(string phoneNumber, CancellationToken cancellationToken);

    /// <summary>
    /// Locks the site's code sends for the whole gym until the current transaction ends, so the
    /// day's limit is counted by one request at a time (BUSINESS_RULES.md §15). Always taken after
    /// <see cref="LockPhoneAsync"/>, never before. Must be called inside <see cref="BeginTransactionAsync"/>.
    /// </summary>
    Task LockGymSignInSendsAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Locks the gym's trainer requests and links until the current transaction ends, so the
    /// members' requests, the trainers' answers and the Owner stopping a trainer change them one at
    /// a time (BUSINESS_RULES.md §15 <i>A member and their trainer</i>). Each then reads what the
    /// one before it saved. Must be called inside <see cref="BeginTransactionAsync"/>.
    /// </summary>
    Task LockCoachingAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Locks one trainer's row until the current transaction ends, so the changes to that trainer's
    /// timetable run one at a time (BUSINESS_RULES.md §15 <i>The trainer's sessions</i>): a second
    /// save from another phone waits, then reads the first. Must be called inside
    /// <see cref="BeginTransactionAsync"/>.
    /// </summary>
    Task LockTrainerAsync(Guid trainerId, CancellationToken cancellationToken);

    /// <summary>
    /// For a use case whose writes must all happen or none: changing a password saves through
    /// Identity's <c>UserManager</c> and then revokes refresh tokens here. Both use this same
    /// scoped context, so one transaction covers both saves.
    /// </summary>
    Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Delays the subscriptions no-overlap exclusion check until <see cref="CommitTransactionAsync"/>
    /// instead of after each write, for a transaction that moves several of one member's
    /// subscriptions at once and must pass through a moment where their date ranges overlap
    /// (task 4.3 unfreeze). Must be called inside <see cref="BeginTransactionAsync"/>.
    /// </summary>
    Task DeferSubscriptionOverlapCheckAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Commits <paramref name="transaction"/>, translating a deferred exclusion-constraint
    /// violation into <see cref="ExclusionConstraintException"/> the same way
    /// <see cref="SaveChangesAsync"/> does for an immediate one. A deferred constraint is
    /// checked at commit, not at the write, so a caller that deferred it with
    /// <see cref="DeferSubscriptionOverlapCheckAsync"/> must commit through here to see that
    /// translation.
    /// </summary>
    Task CommitTransactionAsync(IDbContextTransaction transaction, CancellationToken cancellationToken);

    /// <summary>
    /// Commits the tracked changes as one transaction. The audit interceptor runs first, so
    /// callers must not set <c>CreatedAt</c> or <c>UpdatedAt</c> themselves.
    /// </summary>
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
