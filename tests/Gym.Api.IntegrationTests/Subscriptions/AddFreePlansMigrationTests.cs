using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

using Npgsql;

namespace Gym.Api.IntegrationTests.Subscriptions;

/// <summary>
/// The migration <c>AddFreePlans</c> (task 6.5.39) refuses none of the rows the server holds
/// (CLAUDE.md): every plan sold before it is a paid plan with no reason, a cancelled one and a
/// single visit included, and the new check constraint lets each of them through.
/// </summary>
/// <remarks>
/// Like <see cref="SubscriptionsAtMostThirtySessionsMigrationTests"/>, it runs in a database of its
/// own, migrated only up to the migration before.
/// </remarks>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class AddFreePlansMigrationTests(DatabaseFixture fixture)
{
    private const string MigrationBefore = "20261112110946_AddShopCatalog";

    [Fact]
    public async Task Migrate_PlansSoldBefore_StayPaidPlansWithNoReason()
    {
        var connectionString = await CreateDatabaseAsync();
        await using var db = Context(connectionString);
        await db.GetService<IMigrator>().MigrateAsync(MigrationBefore, cancellationToken: TestContext.Current.CancellationToken);
        var memberId = Guid.CreateVersion7();
        var paid = Guid.CreateVersion7();
        var pricedAtZero = Guid.CreateVersion7();
        var cancelled = Guid.CreateVersion7();
        var single = Guid.CreateVersion7();

        // In SQL, with that day's columns: the model has moved on since.
        await ExecuteAsync(
            connectionString,
            $"""
            INSERT INTO members (id, full_name, normalized_full_name, phone_number, birth_date, is_active, registered_at_desk, created_at)
            VALUES ('{memberId}', 'رضا احمدی', 'رضا احمدی', '+989121234567', '1990-06-15', true, true, now());
            INSERT INTO subscriptions (id, member_id, price, duration_days, total_sessions, start_date, end_date,
                                       used_sessions, total_frozen_days, cancelled_at, cancellation_reason,
                                       is_single_session, created_at)
            VALUES ('{paid}', '{memberId}', 900000, 30, 10, '2026-09-01', '2026-09-30', 4, 0, NULL, NULL, false, now()),
                   ('{pricedAtZero}', '{memberId}', 0, 30, 10, '2026-10-01', '2026-10-30', 0, 0, NULL, NULL, false, now()),
                   ('{cancelled}', '{memberId}', 900000, 30, 10, '2026-11-01', '2026-11-30', 0, 0, now(), 'انصراف', false, now()),
                   ('{single}', '{memberId}', 150000, 1, 1, '2026-09-05', '2026-09-05', 1, 0, NULL, NULL, true, now());
            """);

        await db.Database.MigrateAsync(TestContext.Current.CancellationToken);

        var plans = await db.Subscriptions.AsNoTracking().ToListAsync(TestContext.Current.CancellationToken);
        plans.Count.ShouldBe(4);
        plans.ShouldAllBe(plan => !plan.IsFree && plan.FreeReason == null);
        plans.Single(plan => plan.Id == paid).UsedSessions.ShouldBe(4);
        plans.Single(plan => plan.Id == pricedAtZero).Price.ShouldBe(0m);
    }

    private static AppDbContext Context(string connectionString) => new(
        new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention()
            .Options);

    /// <summary>A new, empty database next to the shared one; the container is thrown away after the run.</summary>
    private async Task<string> CreateDatabaseAsync()
    {
        var name = $"gym_migration_{Guid.NewGuid():N}";
        await ExecuteAsync(fixture.ConnectionString, $"CREATE DATABASE {name}");

        return new NpgsqlConnectionStringBuilder(fixture.ConnectionString) { Database = name }.ConnectionString;
    }

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }
}
