using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.Domain.Benches;
using CodeKitchen.Contracts.Benches;
using Microsoft.Data.Sqlite;

namespace CodeKitchen.Storage.Sqlite.Repositories;

internal sealed class BenchRepository(SqliteConnection connection, SqliteTransaction? transaction) : IBenchRepository
{
    public Task<Bench?> GetAsync(long benchNumber, CancellationToken ct) =>
        Read(connection, transaction, "WHERE id = $id", ("$id", benchNumber));

    public Task<Bench?> GetByOrderAsync(long orderNumber, CancellationToken ct) =>
        Read(connection, transaction, "WHERE assigned_order_id = $orderId", ("$orderId", orderNumber));

    public Task<IReadOnlyList<Bench>> ListAsync(CancellationToken ct)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"SELECT {SelectColumns} FROM benches ORDER BY id;";

        var results = new List<Bench>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            results.Add(Map(reader));
        }

        return Task.FromResult<IReadOnlyList<Bench>>(results);
    }

    public Task<long> InsertAsync(Bench bench, CancellationToken ct)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO benches (path, state, health, assigned_order_id, created_at,
                                 last_prepared_at, last_used_at, diagnostic)
            VALUES ($path, $state, $health, $assignedOrderId, $createdAt,
                    $lastPreparedAt, $lastUsedAt, $diagnostic);
            SELECT last_insert_rowid();
            """;
        command.Parameters.AddWithValue("$path", bench.Path);
        command.Parameters.AddWithValue("$state", bench.State.ToString());
        command.Parameters.AddWithValue("$health", bench.Health.ToString());
        command.Parameters.AddWithValue("$assignedOrderId", bench.AssignedOrderNumber is { } order ? order : DBNull.Value);
        command.Parameters.AddWithValue("$createdAt", SqlColumns.ToUnixMs(bench.CreatedAt));
        command.Parameters.AddWithValue("$lastPreparedAt", bench.LastPreparedAt is { } prepared ? SqlColumns.ToUnixMs(prepared) : DBNull.Value);
        command.Parameters.AddWithValue("$lastUsedAt", bench.LastUsedAt is { } used ? SqlColumns.ToUnixMs(used) : DBNull.Value);
        command.Parameters.AddWithValue("$diagnostic", (object?)bench.Diagnostic ?? DBNull.Value);
        var id = (long)command.ExecuteScalar()!;
        return Task.FromResult(id);
    }

    public Task UpdateAsync(Bench bench, CancellationToken ct)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE benches
            SET path = $path, state = $state, health = $health, assigned_order_id = $assignedOrderId,
                last_prepared_at = $lastPreparedAt, last_used_at = $lastUsedAt, diagnostic = $diagnostic
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", bench.Number);
        command.Parameters.AddWithValue("$path", bench.Path);
        command.Parameters.AddWithValue("$state", bench.State.ToString());
        command.Parameters.AddWithValue("$health", bench.Health.ToString());
        command.Parameters.AddWithValue("$assignedOrderId", bench.AssignedOrderNumber is { } order ? order : DBNull.Value);
        command.Parameters.AddWithValue("$lastPreparedAt", bench.LastPreparedAt is { } prepared ? SqlColumns.ToUnixMs(prepared) : DBNull.Value);
        command.Parameters.AddWithValue("$lastUsedAt", bench.LastUsedAt is { } used ? SqlColumns.ToUnixMs(used) : DBNull.Value);
        command.Parameters.AddWithValue("$diagnostic", (object?)bench.Diagnostic ?? DBNull.Value);
        command.ExecuteNonQuery();
        return Task.CompletedTask;
    }

    public Task DeleteAsync(long benchNumber, CancellationToken ct)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "DELETE FROM benches WHERE id = $id;";
        command.Parameters.AddWithValue("$id", benchNumber);
        command.ExecuteNonQuery();
        return Task.CompletedTask;
    }

    private const string SelectColumns = """
        id, path, state, health, assigned_order_id, created_at, last_prepared_at, last_used_at, diagnostic
        """;

    private static Task<Bench?> Read(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        string where,
        (string Name, object Value) parameter)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"SELECT {SelectColumns} FROM benches {where} LIMIT 1;";
        command.Parameters.AddWithValue(parameter.Name, parameter.Value);

        using var reader = command.ExecuteReader();
        if (!reader.Read())
        {
            return Task.FromResult<Bench?>(null);
        }

        return Task.FromResult<Bench?>(Map(reader));
    }

    public static Bench Map(SqliteDataReader reader)
    {
        var state = Enum.Parse<BenchState>(reader.GetString(2), ignoreCase: false);
        var health = Enum.Parse<BenchHealth>(reader.GetString(3), ignoreCase: false);
        return Bench.Rehydrate(
            reader.GetInt64(0),
            reader.GetString(1),
            state,
            health,
            reader.IsDBNull(4) ? null : reader.GetInt64(4),
            SqlColumns.FromUnixMs(reader.GetInt64(5)),
            reader.IsDBNull(6) ? null : SqlColumns.FromUnixMs(reader.GetInt64(6)),
            reader.IsDBNull(7) ? null : SqlColumns.FromUnixMs(reader.GetInt64(7)),
            reader.IsDBNull(8) ? null : reader.GetString(8));
    }
}
