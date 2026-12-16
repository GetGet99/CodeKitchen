using System.Globalization;
using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.Domain.Kitchens;
using CodeKitchen.Application.Domain.Operations;
using CodeKitchen.Application.Domain.Orders;
using CodeKitchen.Contracts.Orders;
using Microsoft.Data.Sqlite;

namespace CodeKitchen.Storage.Sqlite.Repositories;

internal static class SqlColumns
{
    public static DateTimeOffset FromUnixMs(long value) => DateTimeOffset.FromUnixTimeMilliseconds(value);

    public static long ToUnixMs(DateTimeOffset value) => value.ToUnixTimeMilliseconds();
}

internal sealed class KitchenRepository(SqliteConnection connection, SqliteTransaction? transaction) : IKitchenRepository
{
    public Task<KitchenSetup?> GetSetupAsync(CancellationToken ct)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT id, default_base_ref, setup_script, bench_root,
                   bench_warning_limit, bench_max_limit, created_at, updated_at
            FROM kitchen LIMIT 1;
            """;

        using var reader = command.ExecuteReader();
        if (!reader.Read())
        {
            return Task.FromResult<KitchenSetup?>(null);
        }

        var setup = new KitchenSetup(
            reader.GetInt64(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.IsDBNull(3) ? null : reader.GetString(3),
            reader.GetInt32(4),
            reader.GetInt32(5),
            SqlColumns.FromUnixMs(reader.GetInt64(6)),
            SqlColumns.FromUnixMs(reader.GetInt64(7)));

        return Task.FromResult<KitchenSetup?>(setup);
    }

    public Task SaveSetupAsync(KitchenSetup setup, CancellationToken ct)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO kitchen (id, default_base_ref, setup_script, bench_root,
                                 bench_warning_limit, bench_max_limit, created_at, updated_at)
            VALUES ($id, $defaultBaseRef, $setupScript, $benchRoot,
                    $warningLimit, $maxLimit, $createdAt, $updatedAt)
            ON CONFLICT(id) DO UPDATE SET
                default_base_ref = excluded.default_base_ref,
                setup_script = excluded.setup_script,
                bench_root = excluded.bench_root,
                bench_warning_limit = excluded.bench_warning_limit,
                bench_max_limit = excluded.bench_max_limit,
                updated_at = excluded.updated_at;
            """;
        command.Parameters.AddWithValue("$id", setup.KitchenId);
        command.Parameters.AddWithValue("$defaultBaseRef", setup.DefaultBaseRef);
        command.Parameters.AddWithValue("$setupScript", setup.SetupScript);
        command.Parameters.AddWithValue("$benchRoot", (object?)setup.BenchRoot ?? DBNull.Value);
        command.Parameters.AddWithValue("$warningLimit", setup.BenchWarningLimit);
        command.Parameters.AddWithValue("$maxLimit", setup.BenchMaxLimit);
        command.Parameters.AddWithValue("$createdAt", SqlColumns.ToUnixMs(setup.CreatedAt));
        command.Parameters.AddWithValue("$updatedAt", SqlColumns.ToUnixMs(setup.UpdatedAt));
        command.ExecuteNonQuery();
        return Task.CompletedTask;
    }
}

internal sealed class OrderRepository(SqliteConnection connection, SqliteTransaction? transaction) : IOrderRepository
{
    public Task<Order?> GetAsync(long orderNumber, CancellationToken ct) =>
        Read(connection, transaction, "WHERE id = $id", ("$id", orderNumber));

    public Task<Order?> GetByBranchAsync(string branchName, CancellationToken ct) =>
        Read(connection, transaction, "WHERE branch_name = $branch", ("$branch", branchName));

    public Task<IReadOnlyList<Order>> ListAsync(CancellationToken ct)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT " + SelectColumns + " FROM orders ORDER BY id;";

        var results = new List<Order>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            results.Add(Map(reader));
        }

        return Task.FromResult<IReadOnlyList<Order>>(results);
    }

    public Task<long> InsertAsync(Order order, CancellationToken ct)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO orders (title, status, branch_name, base_ref, created_at, updated_at, started_at, finished_at, diagnostic)
            VALUES ($title, $status, $branchName, $baseRef, $createdAt, $updatedAt, $startedAt, $finishedAt, $diagnostic);
            SELECT last_insert_rowid();
            """;
        command.Parameters.AddWithValue("$title", order.Title);
        command.Parameters.AddWithValue("$status", order.Status.ToString());
        command.Parameters.AddWithValue("$branchName", (object?)order.BranchName ?? DBNull.Value);
        command.Parameters.AddWithValue("$baseRef", (object?)order.BaseRef ?? DBNull.Value);
        command.Parameters.AddWithValue("$createdAt", SqlColumns.ToUnixMs(order.CreatedAt));
        command.Parameters.AddWithValue("$updatedAt", SqlColumns.ToUnixMs(order.UpdatedAt));
        command.Parameters.AddWithValue("$startedAt", order.StartedAt is { } started ? SqlColumns.ToUnixMs(started) : DBNull.Value);
        command.Parameters.AddWithValue("$finishedAt", order.FinishedAt is { } finished ? SqlColumns.ToUnixMs(finished) : DBNull.Value);
        command.Parameters.AddWithValue("$diagnostic", (object?)order.Diagnostic ?? DBNull.Value);
        var id = (long)command.ExecuteScalar()!;
        return Task.FromResult(id);
    }

    public Task UpdateAsync(Order order, CancellationToken ct)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE orders
            SET title = $title, status = $status, branch_name = $branchName, base_ref = $baseRef,
                updated_at = $updatedAt, started_at = $startedAt, finished_at = $finishedAt,
                diagnostic = $diagnostic
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", order.Number);
        command.Parameters.AddWithValue("$title", order.Title);
        command.Parameters.AddWithValue("$status", order.Status.ToString());
        command.Parameters.AddWithValue("$branchName", (object?)order.BranchName ?? DBNull.Value);
        command.Parameters.AddWithValue("$baseRef", (object?)order.BaseRef ?? DBNull.Value);
        command.Parameters.AddWithValue("$updatedAt", SqlColumns.ToUnixMs(order.UpdatedAt));
        command.Parameters.AddWithValue("$startedAt", order.StartedAt is { } started ? SqlColumns.ToUnixMs(started) : DBNull.Value);
        command.Parameters.AddWithValue("$finishedAt", order.FinishedAt is { } finished ? SqlColumns.ToUnixMs(finished) : DBNull.Value);
        command.Parameters.AddWithValue("$diagnostic", (object?)order.Diagnostic ?? DBNull.Value);
        command.ExecuteNonQuery();
        return Task.CompletedTask;
    }

    private const string SelectColumns = """
        id, title, status, branch_name, base_ref, created_at, updated_at, started_at, finished_at, diagnostic
        """;

    private static Task<Order?> Read(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        string where,
        (string Name, object Value) parameter)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"SELECT {SelectColumns} FROM orders {where} LIMIT 1;";
        command.Parameters.AddWithValue(parameter.Name, parameter.Value);

        using var reader = command.ExecuteReader();
        if (!reader.Read())
        {
            return Task.FromResult<Order?>(null);
        }

        return Task.FromResult<Order?>(Map(reader));
    }

    public static Order Map(SqliteDataReader reader)
    {
        var status = Enum.Parse<OrderStatus>(reader.GetString(2), ignoreCase: false);
        var branchName = reader.IsDBNull(3) ? null : reader.GetString(3);
        var baseRef = reader.IsDBNull(4) ? null : reader.GetString(4);

        return Order.Rehydrate(
            reader.GetInt64(0),
            reader.GetString(1),
            status,
            branchName,
            baseRef,
            SqlColumns.FromUnixMs(reader.GetInt64(5)),
            SqlColumns.FromUnixMs(reader.GetInt64(6)),
            reader.IsDBNull(7) ? null : SqlColumns.FromUnixMs(reader.GetInt64(7)),
            reader.IsDBNull(8) ? null : SqlColumns.FromUnixMs(reader.GetInt64(8)),
            reader.IsDBNull(9) ? null : reader.GetString(9));
    }
}
