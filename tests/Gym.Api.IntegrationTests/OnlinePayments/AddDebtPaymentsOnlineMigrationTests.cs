using Gym.Api.IntegrationTests.Infrastructure;
using Gym.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

using Npgsql;

namespace Gym.Api.IntegrationTests.OnlinePayments;

/// <summary>
/// The migration <c>AddDebtPaymentsOnline</c> (task 17.7) refuses none of the online payments there may be
/// (CLAUDE.md): each learns what it was for, and a refund owed to a card, sent or not, moves to its own
/// table and back again.
/// </summary>
/// <remarks>It runs in a database of its own, migrated only up to the migration before.</remarks>
[Collection(DatabaseCollectionDefinition.Name)]
public sealed class AddDebtPaymentsOnlineMigrationTests(DatabaseFixture fixture)
{
    private const string MigrationBefore = "20261227013101_AddDiscountCodes";

    /// <summary>No further than its own: the table it makes for the refunds is gone again since 18.11.</summary>
    private const string TheMigration = "20261227115839_AddDebtPaymentsOnline";

    private const string PurchasesBefore =
        "SELECT to_jsonb(online_payments)::text FROM online_payments ORDER BY id";

    [Fact]
    public async Task Migrate_OnlinePaymentsMadeBefore_AreCarriedThereAndBack()
    {
        var connectionString = await CreateDatabaseAsync();
        await using var db = Context(connectionString);
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(MigrationBefore, cancellationToken: TestContext.Current.CancellationToken);
        var userId = Guid.CreateVersion7();
        var memberId = Guid.CreateVersion7();
        var (sent, waiting, kept) = (Plan.New(), Plan.New(), Plan.New());
        var (chargeId, chargePaymentId, openId) = (Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());

        // In SQL, with that day's columns: the model has moved on since.
        await ExecuteAsync(
            connectionString,
            $"""
            INSERT INTO users (id, full_name, must_change_password, is_active, user_name, normalized_user_name,
                               email_confirmed, phone_number_confirmed, two_factor_enabled, lockout_enabled, access_failed_count)
            VALUES ('{userId}', 'مالک', false, true, 'owner', 'OWNER', false, false, false, true, 0);
            INSERT INTO members (id, full_name, normalized_full_name, phone_number, birth_date, is_active, registered_at_desk, created_at)
            VALUES ('{memberId}', 'رضا احمدی', 'رضا احمدی', '+989121234567', '1990-06-15', true, true, now());
            {Bought(sent, memberId, userId, cancelled: true)}
            {Bought(waiting, memberId, userId, cancelled: true)}
            {Bought(kept, memberId, userId, cancelled: false)}
            UPDATE online_payments
            SET refund_payment_id = '{sent.RefundId}', refund_tracking_number = '140510', refund_sent_at = now(), refund_sent_by_user_id = '{userId}'
            WHERE id = '{sent.OnlineId}';
            UPDATE online_payments SET refund_payment_id = '{waiting.RefundId}' WHERE id = '{waiting.OnlineId}';
            INSERT INTO payments (id, wallet_member_id, wallet_request_id, kind, amount, method, paid_at, created_at)
            VALUES ('{chargePaymentId}', '{memberId}', '{chargeId}', 'Payment', 300000, 'Online', now(), now());
            INSERT INTO online_payments (id, member_id, amount, status, started_at, accepted_at, settled_at, authority, payment_id, discount_amount, created_at)
            VALUES ('{chargeId}', '{memberId}', 300000, 'Paid', now(), now(), now(), 'A-charge', '{chargePaymentId}', 0, now());
            INSERT INTO online_payments (id, member_id, session_count, session_price, amount, status, started_at, discount_amount, created_at)
            VALUES ('{openId}', '{memberId}', 12, 90000, 1080000, 'Open', now(), 0, now());
            """);
        var before = await RowsAsync(connectionString, PurchasesBefore);
        before.Count.ShouldBe(5);

        await migrator.MigrateAsync(TheMigration, cancellationToken: TestContext.Current.CancellationToken);

        (await RowsAsync(connectionString, "SELECT id || '|' || purpose FROM online_payments")).ShouldBe(
            [
                $"{sent.OnlineId}|Plan", $"{waiting.OnlineId}|Plan", $"{kept.OnlineId}|Plan",
                $"{chargeId}|WalletCharge", $"{openId}|Plan",
            ],
            ignoreOrder: true);
        (await RowsAsync(
            connectionString,
            """
            SELECT concat_ws('|', online_payment_id, payment_id, refund_payment_id, tracking_number, sent_by_user_id, sent_at IS NOT NULL)
            FROM online_refunds
            """)).ShouldBe(
            [
                $"{sent.OnlineId}|{sent.PaymentId}|{sent.RefundId}|140510|{userId}|t",
                $"{waiting.OnlineId}|{waiting.PaymentId}|{waiting.RefundId}|f",
            ],
            ignoreOrder: true);

        // Back: every row reads as it did, the refunds in their old columns.
        await migrator.MigrateAsync(MigrationBefore, cancellationToken: TestContext.Current.CancellationToken);

        (await RowsAsync(connectionString, PurchasesBefore)).ShouldBe(before);
    }

    /// <summary>One plan bought online, and what its cancel would write.</summary>
    private sealed record Plan(Guid SubscriptionId, Guid OnlineId, Guid PaymentId, Guid RefundId)
    {
        public static Plan New() =>
            new(Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7(), Guid.CreateVersion7());
    }

    private static string Bought(Plan plan, Guid memberId, Guid userId, bool cancelled)
    {
        var refund = $"""
            INSERT INTO payments (id, subscription_id, kind, amount, method, paid_at, received_by_user_id, reason, created_at)
            VALUES ('{plan.RefundId}', '{plan.SubscriptionId}', 'Refund', 1080000, 'Online', now(), '{userId}', 'انصراف', now());
            UPDATE subscriptions SET cancelled_at = now(), cancellation_reason = 'انصراف' WHERE id = '{plan.SubscriptionId}';
            """;

        return $"""
            INSERT INTO subscriptions (id, member_id, price, discount_amount, duration_days, total_sessions, start_date, end_date,
                                       used_sessions, total_frozen_days, is_single_session, is_free, created_at)
            VALUES ('{plan.SubscriptionId}', '{memberId}', 1080000, 0, 45, 12, '2026-12-01', '2027-01-14', 0, 0, false, false, now());
            INSERT INTO payments (id, subscription_id, kind, amount, method, paid_at, created_at)
            VALUES ('{plan.PaymentId}', '{plan.SubscriptionId}', 'Payment', 1080000, 'Online', now(), now());
            INSERT INTO online_payments (id, member_id, session_count, session_price, amount, status, started_at, accepted_at, settled_at, authority, payment_id, discount_amount, created_at)
            VALUES ('{plan.OnlineId}', '{memberId}', 12, 90000, 1080000, 'Paid', now(), now(), now(), 'A-{plan.OnlineId:N}', '{plan.PaymentId}', 0, now());
            {(cancelled ? refund : string.Empty)}
            """;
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
