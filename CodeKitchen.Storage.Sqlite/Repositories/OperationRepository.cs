using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.Domain.Operations;
using Microsoft.Data.Sqlite;

namespace CodeKitchen.Storage.Sqlite.Repositories;

internal sealed class OperationRepository(SqliteConnection connection, SqliteTransaction? transaction) : IOperationRepository
{
    public Task<long> InsertAsync(OperationRecord record, CancellationToken ct)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO operations (kind, order_id, bench_id, state, started_at, finished_at,
                                    log_path, log_tail, error_code, error_message, recovery_json)
            VALUES ($kind, $orderId, $benchId, $state, $startedAt, $finishedAt,
                    $logPath, $logTail, $errorCode, $errorMessage, $recoveryJson);
            SELECT last_insert_rowid();
            """;
        command.Parameters.AddWithValue("$kind", record.Kind.ToString());
        command.Parameters.AddWithValue("$orderId", record.OrderNumber is { } order ? order : DBNull.Value);
        command.Parameters.AddWithValue("$benchId", record.BenchNumber is { } bench ? bench : DBNull.Value);
        command.Parameters.AddWithValue("$state", record.State.ToString());
        command.Parameters.AddWithValue("$startedAt", SqlColumns.ToUnixMs(record.StartedAt));
        command.Parameters.AddWithValue("$finishedAt", record.FinishedAt is { } finished ? SqlColumns.ToUnixMs(finished) : DBNull.Value);
        command.Parameters.AddWithValue("$logPath", record.LogPath);
        command.Parameters.AddWithValue("$logTail", (object?)record.LogTail ?? DBNull.Value);
        command.Parameters.AddWithValue("$errorCode", (object?)record.ErrorCode ?? DBNull.Value);
        command.Parameters.AddWithValue("$errorMessage", (object?)record.ErrorMessage ?? DBNull.Value);
        command.Parameters.AddWithValue("$recoveryJson", (object?)record.RecoveryJson ?? DBNull.Value);
        var id = (long)command.ExecuteScalar()!;
        return Task.FromResult(id);
    }

    public Task UpdateAsync(OperationRecord record, CancellationToken ct)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE operations
            SET state = $state, finished_at = $finishedAt, log_path = $logPath,
                log_tail = $logTail, error_code = $errorCode, error_message = $errorMessage
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", record.Id);
        command.Parameters.AddWithValue("$state", record.State.ToString());
        command.Parameters.AddWithValue("$finishedAt", record.FinishedAt is { } finished ? SqlColumns.ToUnixMs(finished) : DBNull.Value);
        command.Parameters.AddWithValue("$logPath", record.LogPath);
        command.Parameters.AddWithValue("$logTail", (object?)record.LogTail ?? DBNull.Value);
        command.Parameters.AddWithValue("$errorCode", (object?)record.ErrorCode ?? DBNull.Value);
        command.Parameters.AddWithValue("$errorMessage", (object?)record.ErrorMessage ?? DBNull.Value);
        command.ExecuteNonQuery();
        return Task.CompletedTask;
    }

    public Task<OperationRecord?> GetAsync(long operationId, CancellationToken ct)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"SELECT {SelectColumns} FROM operations WHERE id = $id LIMIT 1;";
        command.Parameters.AddWithValue("$id", operationId);

        using var reader = command.ExecuteReader();
        if (!reader.Read())
        {
            return Task.FromResult<OperationRecord?>(null);
        }

        return Task.FromResult<OperationRecord?>(Map(reader));
    }

    public Task<IReadOnlyList<OperationRecord>> ListRunningAsync(CancellationToken ct)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"SELECT {SelectColumns} FROM operations WHERE state = 'Running';";

        var results = new List<OperationRecord>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            results.Add(Map(reader));
        }

        return Task.FromResult<IReadOnlyList<OperationRecord>>(results);
    }

    public Task MarkRunningInterruptedAsync(DateTimeOffset now, CancellationToken ct)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE operations
            SET state = 'Interrupted', finished_at = $finishedAt
            WHERE state = 'Running';
            """;
        command.Parameters.AddWithValue("$finishedAt", SqlColumns.ToUnixMs(now));
        command.ExecuteNonQuery();
        return Task.CompletedTask;
    }

    private const string SelectColumns = """
        id, kind, order_id, bench_id, state, started_at, finished_at, log_path, log_tail, error_code, error_message, recovery_json
        """;

    private static OperationRecord Map(SqliteDataReader reader)
    {
        var kind = Enum.Parse<OperationKind>(reader.GetString(1), ignoreCase: false);
        var state = Enum.Parse<OperationState>(reader.GetString(4), ignoreCase: false);
        return OperationRecord.Rehydrate(
            reader.GetInt64(0),
            kind,
            reader.IsDBNull(2) ? null : reader.GetInt64(2),
            reader.IsDBNull(3) ? null : reader.GetInt64(3),
            state,
            SqlColumns.FromUnixMs(reader.GetInt64(5)),
            reader.IsDBNull(6) ? null : SqlColumns.FromUnixMs(reader.GetInt64(6)),
            reader.GetString(7),
            reader.IsDBNull(8) ? null : reader.GetString(8),
            reader.IsDBNull(9) ? null : reader.GetString(9),
            reader.IsDBNull(10) ? null : reader.GetString(10),
            reader.IsDBNull(11) ? null : reader.GetString(11));
    }
}
