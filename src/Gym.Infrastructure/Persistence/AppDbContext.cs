using Gym.Application.Common;
using Gym.Application.Subscriptions;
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
using Gym.Infrastructure.Identity;

using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

using Npgsql;

namespace Gym.Infrastructure.Persistence;

/// <summary>
/// The single EF Core context for the whole modular monolith. It implements
/// <see cref="IAppDbContext"/> so use cases can depend on the interface instead of on this
/// class, and it is registered together with the audit interceptor in
/// <c>DependencyInjection.AddInfrastructure</c>.
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<User, IdentityRole<Guid>, Guid>(options), IAppDbContext
{
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<TrustedDevice> TrustedDevices => Set<TrustedDevice>();

    /// <summary>
    /// Written only by the audit interceptor. Application sees it through
    /// <c>IAppDbContext.AuditLogs</c>, a read-only query (task 11.1).
    /// </summary>
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    IQueryable<AuditLog> IAppDbContext.AuditLogs => AuditLogs.AsNoTracking();

    public DbSet<Member> Members => Set<Member>();

    public DbSet<PriceList> PriceLists => Set<PriceList>();

    public DbSet<DiscountCode> DiscountCodes => Set<DiscountCode>();

    public DbSet<Announcement> Announcements => Set<Announcement>();

    public DbSet<SeenAnnouncement> SeenAnnouncements => Set<SeenAnnouncement>();

    public DbSet<Subscription> Subscriptions => Set<Subscription>();

    public DbSet<Payment> Payments => Set<Payment>();

    public DbSet<OnlinePayment> OnlinePayments => Set<OnlinePayment>();

    public DbSet<OnlinePaymentItem> OnlinePaymentItems => Set<OnlinePaymentItem>();

    public DbSet<OnlineRefund> OnlineRefunds => Set<OnlineRefund>();

    public DbSet<WalletSettings> WalletSettings => Set<WalletSettings>();

    public DbSet<Locker> Lockers => Set<Locker>();

    public DbSet<Attendance> Attendances => Set<Attendance>();

    public DbSet<LastEntrySchedule> LastEntrySchedules => Set<LastEntrySchedule>();

    public DbSet<ServiceCharge> ServiceCharges => Set<ServiceCharge>();

    public DbSet<ProductCategory> ProductCategories => Set<ProductCategory>();

    public DbSet<Product> Products => Set<Product>();

    public DbSet<CafeOrder> CafeOrders => Set<CafeOrder>();

    public DbSet<CafeOrderItem> CafeOrderItems => Set<CafeOrderItem>();

    public DbSet<ExpenseCategory> ExpenseCategories => Set<ExpenseCategory>();

    public DbSet<Expense> Expenses => Set<Expense>();

    public DbSet<Payable> Payables => Set<Payable>();

    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<SmsSettings> SmsSettings => Set<SmsSettings>();

    public DbSet<SmsBroadcast> SmsBroadcasts => Set<SmsBroadcast>();

    public DbSet<ShopSettings> ShopSettings => Set<ShopSettings>();

    public DbSet<ShopCategory> ShopCategories => Set<ShopCategory>();

    public DbSet<ShopProduct> ShopProducts => Set<ShopProduct>();

    public DbSet<ShopPhoto> ShopPhotos => Set<ShopPhoto>();

    public DbSet<SignInCode> SignInCodes => Set<SignInCode>();

    public DbSet<SignInCodeSend> SignInCodeSends => Set<SignInCodeSend>();

    public DbSet<SiteAccount> SiteAccounts => Set<SiteAccount>();

    public DbSet<SiteRefreshToken> SiteRefreshTokens => Set<SiteRefreshToken>();

    public DbSet<Trainer> Trainers => Set<Trainer>();

    public DbSet<TrainerRequest> TrainerRequests => Set<TrainerRequest>();

    public DbSet<TrainerLink> TrainerLinks => Set<TrainerLink>();

    public DbSet<CoachingPeriod> CoachingPeriods => Set<CoachingPeriod>();

    public DbSet<RenewalRequest> RenewalRequests => Set<RenewalRequest>();

    public DbSet<MonthlyTopStudent> MonthlyTopStudents => Set<MonthlyTopStudent>();

    public DbSet<TopStudentsRun> TopStudentsRuns => Set<TopStudentsRun>();

    public DbSet<WeekPattern> WeekPatterns => Set<WeekPattern>();

    public DbSet<TimetableDay> TimetableDays => Set<TimetableDay>();

    public DbSet<SessionNote> SessionNotes => Set<SessionNote>();

    public DbSet<FixedSchedule> FixedSchedules => Set<FixedSchedule>();

    public DbSet<SessionSkip> SessionSkips => Set<SessionSkip>();

    public DbSet<SessionBooking> SessionBookings => Set<SessionBooking>();

    public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();

    public DbSet<ScheduleRequest> ScheduleRequests => Set<ScheduleRequest>();

    public DbSet<SessionCancellation> SessionCancellations => Set<SessionCancellation>();

    public Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken) =>
        Database.BeginTransactionAsync(cancellationToken);

    /// <summary>
    /// <c>SELECT ... FOR UPDATE</c> on the member's row: held until the transaction ends, so a
    /// second transaction asking for the same lock waits instead of reading a stale calendar.
    /// </summary>
    public Task LockMemberAsync(Guid memberId, CancellationToken cancellationToken)
    {
        if (Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("A row lock outside a transaction is released at once; begin one first.");
        }

        return Database.ExecuteSqlAsync($"SELECT 1 FROM members WHERE id = {memberId} FOR UPDATE", cancellationToken);
    }

    /// <summary>The same row lock as <see cref="LockMemberAsync"/>, on one discount code.</summary>
    public Task LockDiscountCodeAsync(string code, CancellationToken cancellationToken)
    {
        if (Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("A row lock outside a transaction is released at once; begin one first.");
        }

        return Database.ExecuteSqlAsync($"SELECT 1 FROM discount_codes WHERE code = {code} FOR UPDATE", cancellationToken);
    }

    /// <summary>The same row lock as <see cref="LockMemberAsync"/>, on one trainer.</summary>
    public Task LockTrainerAsync(Guid trainerId, CancellationToken cancellationToken)
    {
        if (Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("A row lock outside a transaction is released at once; begin one first.");
        }

        return Database.ExecuteSqlAsync($"SELECT 1 FROM trainers WHERE id = {trainerId} FOR UPDATE", cancellationToken);
    }

    /// <summary>The same row lock as <see cref="LockMemberAsync"/>, on one visit.</summary>
    public Task LockAttendanceAsync(Guid attendanceId, CancellationToken cancellationToken)
    {
        if (Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("A row lock outside a transaction is released at once; begin one first.");
        }

        return Database.ExecuteSqlAsync($"SELECT 1 FROM attendances WHERE id = {attendanceId} FOR UPDATE", cancellationToken);
    }

    /// <summary>
    /// A transaction-scoped advisory lock: Postgres's lock on a number the application chooses,
    /// released by itself at commit or rollback. The two-key form keeps these apart from any other
    /// advisory lock: the first key says "a phone's sign-in", the second is the number's hash. Two
    /// numbers with the same hash only wait for each other, which is harmless.
    /// </summary>
    public Task LockPhoneAsync(string phoneNumber, CancellationToken cancellationToken)
    {
        if (Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("An advisory lock outside a transaction is released at once; begin one first.");
        }

        return Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock({SignInLockKey}, hashtext({phoneNumber}))",
            cancellationToken);
    }

    /// <summary>
    /// The same kind of lock, on the gym's code sends as a whole: the same first key, and 0 as the
    /// second. A phone whose hash happens to be 0 only shares this wait; a session that already
    /// holds an advisory lock may take it again, so it never waits for itself.
    /// </summary>
    public Task LockGymSignInSendsAsync(CancellationToken cancellationToken)
    {
        if (Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("An advisory lock outside a transaction is released at once; begin one first.");
        }

        return Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({SignInLockKey}, {GymSendsLockId})", cancellationToken);
    }

    /// <summary>
    /// The same kind of lock, on the gym's trainer requests and links as a whole: its own first key,
    /// so it never waits for a sign-in. Few members change trainer, so one lock for the gym costs
    /// nothing and leaves no order of locks to get wrong.
    /// </summary>
    public Task LockCoachingAsync(CancellationToken cancellationToken)
    {
        if (Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("An advisory lock outside a transaction is released at once; begin one first.");
        }

        return Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({CoachingLockKey}, 0)", cancellationToken);
    }

    /// <summary>The first key of the site sign-in's advisory locks (15 for Phase 15).</summary>
    private const int SignInLockKey = 15;

    /// <summary>The second key of <see cref="LockGymSignInSendsAsync"/>'s lock.</summary>
    private const int GymSendsLockId = 0;

    /// <summary>The first key of <see cref="LockCoachingAsync"/>'s lock (154 for task 15.4).</summary>
    private const int CoachingLockKey = 154;

    /// <inheritdoc cref="IAppDbContext.DeferSubscriptionOverlapCheckAsync"/>
    public Task DeferSubscriptionOverlapCheckAsync(CancellationToken cancellationToken)
    {
        if (Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Deferring a constraint outside a transaction has no effect; begin one first.");
        }

        // The constraint name cannot be a parameter: Postgres does not allow binding identifiers.
        // SubscriptionConstraints.NoOverlap is a compile-time constant, not user input.
        return Database.ExecuteSqlRawAsync($"SET CONSTRAINTS {SubscriptionConstraints.NoOverlap} DEFERRED", cancellationToken);
    }

    /// <inheritdoc cref="IAppDbContext.CommitTransactionAsync"/>
    public async Task CommitTransactionAsync(IDbContextTransaction transaction, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(transaction);

        try
        {
            await transaction.CommitAsync(cancellationToken);
        }
        catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.ExclusionViolation)
        {
            throw new ExclusionConstraintException(exception.ConstraintName ?? string.Empty, exception);
        }
    }

    /// <summary>
    /// Translates a Postgres unique violation (SQLSTATE 23505) into Application's
    /// <see cref="UniqueConstraintException"/>, a foreign key violation (23503) into
    /// <see cref="ForeignKeyConstraintException"/>, and an exclusion violation (23P01) into
    /// <see cref="ExclusionConstraintException"/>, naming the constraint, so handlers can answer
    /// the expected race with a 409 without knowing which database is behind them.
    /// </summary>
    /// <remarks>
    /// Every async save goes through this overload, including the parameterless one and
    /// Identity's stores. The synchronous path is not used by this application.
    /// </remarks>
    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        try
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        catch (DbUpdateException exception)
            when (exception is not UniqueConstraintException &&
                  exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } unique)
        {
            throw new UniqueConstraintException(unique.ConstraintName ?? string.Empty, exception);
        }
        catch (DbUpdateException exception)
            when (exception is not ForeignKeyConstraintException &&
                  exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation } foreignKey)
        {
            throw new ForeignKeyConstraintException(foreignKey.ConstraintName ?? string.Empty, exception);
        }
        catch (DbUpdateException exception)
            when (exception is not ExclusionConstraintException &&
                  exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.ExclusionViolation } exclusion)
        {
            throw new ExclusionConstraintException(exclusion.ConstraintName ?? string.Empty, exclusion);
        }
        catch (PostgresException exclusion) when (exclusion.SqlState == PostgresErrorCodes.ExclusionViolation)
        {
            // A deferred constraint is checked at COMMIT, and the commit's error is not wrapped
            // in a DbUpdateException. A handler that commits its own transaction (task 4.3)
            // meets it at CommitAsync instead and must translate it there.
            throw new ExclusionConstraintException(exclusion.ConstraintName ?? string.Empty, exclusion);
        }
        catch (PostgresException unique) when (unique.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            // The same for a deferred unique constraint: the shop's positions and labels
            // (migration AddShopCatalog) are checked at COMMIT, so a reorder may pass through a
            // moment where two rows share a position.
            throw new UniqueConstraintException(
                unique.ConstraintName ?? string.Empty,
                new DbUpdateException($"Unique constraint {unique.ConstraintName} was violated.", unique));
        }
    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        // Identity's base OnModelCreating registers Users/Roles/UserRoles/etc. and names
        // their tables AspNetUsers, AspNetRoles, and so on. It has to run before
        // ApplyConfigurationsFromAssembly below, or UserConfiguration's ToTable("users")
        // would apply first and then be silently overwritten back to "AspNetUsers".
        base.OnModelCreating(builder);

        // Trigram indexes for "contains" searches (MemberConfiguration). A standard Postgres
        // extension, not a NuGet package; the migration runs CREATE EXTENSION IF NOT EXISTS.
        builder.HasPostgresExtension("pg_trgm");

        // GiST indexes on plain columns such as member_id, needed by the exclusion constraint
        // that keeps a member's subscriptions from overlapping (migration AddSubscriptions).
        // Ships with Postgres, like pg_trgm.
        builder.HasPostgresExtension("btree_gist");

        // Picks up every IEntityTypeConfiguration<T> in Gym.Infrastructure, so adding an
        // entity is "add one configuration file" and never "also remember to register it".
        builder.ApplyConfigurationsFromAssembly(AssemblyReference.Assembly);

        RenameIdentityTables(builder);
    }

    /// <summary>
    /// Renames the Identity tables that have no dedicated <see cref="IEntityTypeConfiguration{T}"/>
    /// of their own, from Identity's default "AspNetXxx" to snake_case, matching every other
    /// table in this schema.
    /// </summary>
    private static void RenameIdentityTables(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<IdentityRole<Guid>>().ToTable("roles");
        modelBuilder.Entity<IdentityUserRole<Guid>>().ToTable("user_roles");

        // One role per account (§16, 16.2): the Owner, a staff member or a shop admin, never two.
        // Identity allows many; the code only ever adds one, and this index makes the database
        // refuse a second as well, so a shop admin can never also hold Staff by accident.
        modelBuilder.Entity<IdentityUserRole<Guid>>()
            .HasIndex(r => r.UserId)
            .IsUnique()
            .HasDatabaseName("ux_user_roles_user_id");

        modelBuilder.Entity<IdentityUserClaim<Guid>>().ToTable("user_claims");
        modelBuilder.Entity<IdentityUserLogin<Guid>>().ToTable("user_logins");
        modelBuilder.Entity<IdentityUserToken<Guid>>().ToTable("user_tokens");
        modelBuilder.Entity<IdentityRoleClaim<Guid>>().ToTable("role_claims");
    }
}
