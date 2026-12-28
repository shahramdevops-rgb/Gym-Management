using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

using Npgsql;

namespace Gym.Api.IntegrationTests.Payments;

/// <summary>
/// The migration <c>AddCancelledMoneyToWallet</c> (task 18.11) refuses no payment there may be (CLAUDE.md):
/// what was paid online and cancelled so far goes on its member's wallet, what was already sent to a card
/// has left it again, and every other row stays as it was.
/// </summary>
/// <remarks>It runs in a database of its own, migrated only up to the migration before.</remarks>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class AddCancelledMoneyToWalletMigrationTests(DatabaseFixture fixture)
{
    private const string MigrationBefore = "20261227151345_AddAnnouncements";

    private const string EveryPayment =
        """
        SELECT concat_ws('|', id, kind, method, arrived_by, wallet_member_id, amount::bigint, reference_number)
        FROM payments WHERE num_nonnulls(subscription_id, service_charge_id, cafe_order_id) = 1
        """;

    [Fact]
    public async Task Migrate_MoneyPaidOnlineAndCancelledBefore_IsOnTheWalletUnlessItWasSent()
    {
        var connectionString = await CreateDatabaseAsync();
        await using var db = Context(connectionString);
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(MigrationBefore, cancellationToken: TestContext.Current.CancellationToken);
        var (userId, memberId, planId, orderId) =
            (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
        var (planOnline, orderOnline) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        var (inCash, cashBack) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        var (planPaid, planBack) = (Guid.CreateVersion7(), Guid.CreateVersion7());
        var (orderPaid, orderBack) = (Guid.CreateVersion7(), Guid.CreateVersion7());

        // In SQL, with that day's columns. A plan paid partly in cash and partly online, its transfer still to
        // be made; an order paid online, already sent back.
        await ExecuteAsync(
            connectionString,
            $"""
            INSERT INTO users (id, full_name, must_change_password, is_active, user_name, normalized_user_name,
                               email_confirmed, phone_number_confirmed, two_factor_enabled, lockout_enabled, access_failed_count)
            VALUES ('{userId}', 'مالک', false, true, 'owner', 'OWNER', false, false, false, true, 0);
            INSERT INTO members (id, full_name, normalized_full_name, phone_number, birth_date, is_active, registered_at_desk, created_at)
            VALUES ('{memberId}', 'رضا احمدی', 'رضا احمدی', '+989121234567', '1990-06-15', true, true, now());
            INSERT INTO subscriptions (id, member_id, price, discount_amount, duration_days, total_sessions, start_date, end_date,
                                       used_sessions, total_frozen_days, is_single_session, is_free, cancelled_at, cancellation_reason, created_at)
            VALUES ('{planId}', '{memberId}', 1080000, 0, 45, 12, '2026-12-01', '2027-01-14', 0, 0, false, false, now(), 'انصراف', now());
            INSERT INTO cafe_orders (id, member_id, total_amount, ordered_on, placed_by_user_id, cancelled_at, cancel_reason, cancelled_by_user_id, created_at)
            VALUES ('{orderId}', '{memberId}', 30000, '2026-12-01', '{userId}', now(), 'انصراف', '{userId}', now());
            INSERT INTO payments (id, subscription_id, cafe_order_id, kind, amount, method, reference_number, paid_at, received_by_user_id, reason, created_at)
            VALUES ('{inCash}', '{planId}', NULL, 'Payment', 80000, 'Cash', NULL, now(), '{userId}', NULL, now()),
                   ('{planPaid}', '{planId}', NULL, 'Payment', 1000000, 'Online', '201', now(), NULL, NULL, now()),
                   ('{cashBack}', '{planId}', NULL, 'Refund', 80000, 'Cash', NULL, now(), '{userId}', 'انصراف', now()),
                   ('{planBack}', '{planId}', NULL, 'Refund', 1000000, 'Online', NULL, now(), '{userId}', 'انصراف', now()),
                   ('{orderPaid}', NULL, '{orderId}', 'Payment', 30000, 'Online', '202', now(), NULL, NULL, now()),
                   ('{orderBack}', NULL, '{orderId}', 'Refund', 30000, 'Online', NULL, now(), '{userId}', 'انصراف', now());
            INSERT INTO online_payments (id, member_id, purpose, amount, status, started_at, accepted_at, settled_at, authority, payment_id, discount_amount, created_at)
            VALUES ('{planOnline}', '{memberId}', 'Debt', 1000000, 'Paid', now(), now(), now(), 'A-1', '{planPaid}', 0, now()),
                   ('{orderOnline}', '{memberId}', 'Debt', 30000, 'Paid', now(), now(), now(), 'A-2', '{orderPaid}', 0, now());
            INSERT INTO online_refunds (id, online_payment_id, payment_id, refund_payment_id, tracking_number, sent_at, sent_by_user_id, created_at)
            VALUES (gen_random_uuid(), '{planOnline}', '{planPaid}', '{planBack}', NULL, NULL, NULL, now()),
                   (gen_random_uuid(), '{orderOnline}', '{orderPaid}', '{orderBack}', '140510', now(), '{userId}', now());
            """);

        await migrator.MigrateAsync(cancellationToken: TestContext.Current.CancellationToken);

        (await RowsAsync(connectionString, EveryPayment)).ShouldBe(
            [
                $"{inCash}|Payment|Cash|80000",
                $"{cashBack}|Refund|Cash|80000",
                $"{planPaid}|Payment|Online|1000000|201",
                $"{planBack}|Refund|Wallet|Online|{memberId}|1000000",
                $"{orderPaid}|Payment|Online|30000|202",
                $"{orderBack}|Refund|Wallet|Online|{memberId}|30000",
            ],
            ignoreOrder: true);
        // The transfer that was made is the wallet's own giving back, with its number and who made it.
        (await RowsAsync(
            connectionString,
            """
            SELECT concat_ws('|', wallet_member_id, kind, method, amount::bigint, reference_number, received_by_user_id, wallet_request_id IS NOT NULL)
            FROM payments WHERE num_nonnulls(subscription_id, service_charge_id, cafe_order_id) = 0
            """)).ShouldHaveSingleItem().ShouldBe($"{memberId}|Refund|BankTransfer|30000|140510|{userId}|t");

        // Back: each goes the way it came, as the older version writes it.
        await migrator.MigrateAsync(MigrationBefore, cancellationToken: TestContext.Current.CancellationToken);

        (await RowsAsync(connectionString, EveryPayment.Replace("arrived_by, ", string.Empty, StringComparison.Ordinal))).ShouldBe(
            [
                $"{inCash}|Payment|Cash|80000",
                $"{cashBack}|Refund|Cash|80000",
                $"{planPaid}|Payment|Online|1000000|201",
                $"{planBack}|Refund|Online|1000000",
                $"{orderPaid}|Payment|Online|30000|202",
                $"{orderBack}|Refund|Online|30000",
            ],
            ignoreOrder: true);
    }

    private static async Task<List<string>> RowsAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new NpgsqlCommand(sql, connection);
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
