using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

using Npgsql;

namespace Gym.Api.IntegrationTests.Payments;

/// <summary>
/// The wallet's migrations on the payments, <c>AddMemberWallet</c> (task 18.1) and
/// <c>AddWalletRequestId</c> (task 18.4), refuse none of the payments the server holds (CLAUDE.md) and
/// change none of them: each is on an item, by one of the desk's three methods, and moves no wallet.
/// </summary>
/// <remarks>It runs in a database of its own, migrated only up to the migration before.</remarks>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class AddMemberWalletMigrationTests(DatabaseFixture fixture)
{
    private const string MigrationBefore = "20261216172207_AddTopStudents";

    [Fact]
    public async Task Migrate_PaymentsTakenBefore_StayAsTheyWere()
    {
        var connectionString = await CreateDatabaseAsync();
        await using var db = Context(connectionString);
        await db.GetService<IMigrator>().MigrateAsync(MigrationBefore, cancellationToken: TestContext.Current.CancellationToken);
        var memberId = Guid.CreateVersion7();
        var planId = Guid.CreateVersion7();
        var userId = Guid.CreateVersion7();
        var settlementId = Guid.CreateVersion7();
        var visitId = Guid.CreateVersion7();
        var chargeId = Guid.CreateVersion7();
        var orderId = Guid.CreateVersion7();

        // In SQL, with that day's columns: the model has moved on since.
        await ExecuteAsync(
            connectionString,
            $"""
            INSERT INTO users (id, full_name, must_change_password, is_active, user_name, normalized_user_name,
                               email_confirmed, phone_number_confirmed, two_factor_enabled, lockout_enabled, access_failed_count)
            VALUES ('{userId}', 'سارا میزبان', false, true, 'staff', 'STAFF', false, false, false, true, 0);
            INSERT INTO members (id, full_name, normalized_full_name, phone_number, birth_date, is_active, registered_at_desk, created_at)
            VALUES ('{memberId}', 'رضا احمدی', 'رضا احمدی', '+989121234567', '1990-06-15', true, true, now());
            INSERT INTO subscriptions (id, member_id, price, duration_days, total_sessions, start_date, end_date,
                                       used_sessions, total_frozen_days, is_single_session, is_free, created_at)
            VALUES ('{planId}', '{memberId}', 900000, 30, 10, '2026-12-01', '2026-12-30', 0, 0, false, false, now());
            INSERT INTO attendances (id, member_id, subscription_id, checked_in_at, checked_out_at, is_cardio_only, created_at)
            VALUES ('{visitId}', '{memberId}', '{planId}', now() - interval '2 hours', now(), false, now());
            INSERT INTO service_charges (id, member_id, attendance_id, kind, amount, charged_on, recorded_by_user_id, created_at)
            VALUES ('{chargeId}', '{memberId}', '{visitId}', 'Cardio', 50000, '2026-12-01', '{userId}', now());
            INSERT INTO cafe_orders (id, member_id, total_amount, ordered_on, placed_by_user_id, created_at)
            VALUES ('{orderId}', '{memberId}', 30000, '2026-12-01', '{userId}', now());
            INSERT INTO payments (id, subscription_id, service_charge_id, cafe_order_id, kind, amount, method,
                                  reference_number, paid_at, received_by_user_id, reason, settlement_id, created_at)
            VALUES (gen_random_uuid(), '{planId}', NULL, NULL, 'Payment', 500000, 'Card', NULL, now(), '{userId}', NULL, NULL, now()),
                   (gen_random_uuid(), '{planId}', NULL, NULL, 'Payment', 100000, 'BankTransfer', '778899', now(), '{userId}', NULL, NULL, now()),
                   (gen_random_uuid(), '{planId}', NULL, NULL, 'Refund', 500000, 'Card', NULL, now(), '{userId}', 'انصراف', NULL, now()),
                   (gen_random_uuid(), NULL, '{chargeId}', NULL, 'Payment', 50000, 'Cash', NULL, now(), '{userId}', NULL, '{settlementId}', now()),
                   (gen_random_uuid(), NULL, NULL, '{orderId}', 'Payment', 30000, 'Cash', NULL, now(), '{userId}', NULL, '{settlementId}', now());
            """);
        var before = await RowsAsync(connectionString);

        await db.Database.MigrateAsync(TestContext.Current.CancellationToken);

        // Every column that was there reads as it did; the wallet's own are empty on each.
        before.Count.ShouldBe(5);
        (await RowsAsync(connectionString)).ShouldBe(before);
        var payments = await db.Payments.AsNoTracking().ToListAsync(TestContext.Current.CancellationToken);
        payments.Count.ShouldBe(5);
        payments.ShouldAllBe(payment => payment.WalletMemberId == null && payment.WalletRequestId == null
            && payment.ArrivedBy == null && payment.UndoesPaymentId == null);
    }

    /// <summary>Each payment as JSON, whatever columns it has, without those the wallet adds.</summary>
    private static async Task<List<string>> RowsAsync(string connectionString)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(
            "SELECT (to_jsonb(payments) - 'wallet_member_id' - 'wallet_request_id' - 'arrived_by' - 'undoes_payment_id')::text FROM payments ORDER BY id", connection);
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);

        var rows = new List<string>();
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
        {
            rows.Add(reader.GetString(0));
        }

        return rows;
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
