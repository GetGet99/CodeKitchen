using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Contracts.Agents;
using Microsoft.Data.Sqlite;

namespace CodeKitchen.Storage.Sqlite.Repositories;

internal sealed class ChatSessionRepository(SqliteConnection connection, SqliteTransaction? transaction)
    : IChatSessionRepository
{
    public Task<ChatSessionRecord?> GetAsync(string sessionId, CancellationToken ct)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"SELECT {SelectColumns} FROM chat_sessions WHERE id = $id LIMIT 1;";
        command.Parameters.AddWithValue("$id", sessionId);
        using var reader = command.ExecuteReader();
        return Task.FromResult(reader.Read() ? Map(reader) : null);
    }

    public Task<IReadOnlyList<ChatSessionRecord>> ListByOrderAsync(long orderNumber, CancellationToken ct)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"SELECT {SelectColumns} FROM chat_sessions WHERE order_id = $orderId ORDER BY updated_at, id;";
        command.Parameters.AddWithValue("$orderId", orderNumber);

        var sessions = new List<ChatSessionRecord>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            sessions.Add(Map(reader));
        }

        return Task.FromResult<IReadOnlyList<ChatSessionRecord>>(sessions);
    }

    public Task InsertAsync(ChatSessionRecord session, CancellationToken ct)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO chat_sessions (
                id, order_id, agent_profile_id, agent_profile_name, external_session_id,
                title, status, capabilities, last_turn_completed, created_at, updated_at
            ) VALUES (
                $id, $orderId, $profileId, $profileName, $externalSessionId,
                $title, $status, $capabilities, $lastTurnCompleted, $createdAt, $updatedAt
            );
            """;
        AddParameters(command, session);
        command.ExecuteNonQuery();
        return Task.CompletedTask;
    }

    public Task UpdateAsync(ChatSessionRecord session, CancellationToken ct)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE chat_sessions
            SET agent_profile_id = $profileId,
                agent_profile_name = $profileName,
                external_session_id = $externalSessionId,
                title = $title,
                status = $status,
                capabilities = $capabilities,
                last_turn_completed = $lastTurnCompleted,
                updated_at = $updatedAt
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", session.Id);
        command.Parameters.AddWithValue("$profileId", session.AgentProfileId);
        command.Parameters.AddWithValue("$profileName", session.AgentProfileName);
        command.Parameters.AddWithValue("$externalSessionId", (object?)session.ExternalSessionId ?? DBNull.Value);
        command.Parameters.AddWithValue("$title", session.Title);
        command.Parameters.AddWithValue("$status", session.Status.ToString());
        command.Parameters.AddWithValue("$capabilities", Encode(session.Capabilities));
        command.Parameters.AddWithValue("$lastTurnCompleted", session.LastTurnCompleted ? 1 : 0);
        command.Parameters.AddWithValue("$updatedAt", SqlColumns.ToUnixMs(session.UpdatedAt));
        command.ExecuteNonQuery();
        return Task.CompletedTask;
    }

    private const string SelectColumns = """
        id, order_id, agent_profile_id, agent_profile_name, external_session_id,
        title, status, capabilities, last_turn_completed, created_at, updated_at
        """;

    private static void AddParameters(SqliteCommand command, ChatSessionRecord session)
    {
        command.Parameters.AddWithValue("$id", session.Id);
        command.Parameters.AddWithValue("$orderId", session.OrderNumber);
        command.Parameters.AddWithValue("$profileId", session.AgentProfileId);
        command.Parameters.AddWithValue("$profileName", session.AgentProfileName);
        command.Parameters.AddWithValue("$externalSessionId", (object?)session.ExternalSessionId ?? DBNull.Value);
        command.Parameters.AddWithValue("$title", session.Title);
        command.Parameters.AddWithValue("$status", session.Status.ToString());
        command.Parameters.AddWithValue("$capabilities", Encode(session.Capabilities));
        command.Parameters.AddWithValue("$lastTurnCompleted", session.LastTurnCompleted ? 1 : 0);
        command.Parameters.AddWithValue("$createdAt", SqlColumns.ToUnixMs(session.CreatedAt));
        command.Parameters.AddWithValue("$updatedAt", SqlColumns.ToUnixMs(session.UpdatedAt));
    }

    private static ChatSessionRecord Map(SqliteDataReader reader) =>
        new(
            reader.GetString(0),
            reader.GetInt64(1),
            reader.GetString(2),
            reader.GetString(3),
            reader.IsDBNull(4) ? null : reader.GetString(4),
            reader.GetString(5),
            Enum.Parse<ChatSessionStatus>(reader.GetString(6), ignoreCase: false),
            reader.GetInt64(8) != 0,
            Decode(reader.GetInt64(7)),
            SqlColumns.FromUnixMs(reader.GetInt64(9)),
            SqlColumns.FromUnixMs(reader.GetInt64(10)));

    private static long Encode(ChatCapabilities capabilities)
    {
        long value = 0;
        value |= capabilities.SessionHistoryReplay ? 1L << 0 : 0;
        value |= capabilities.SessionResume ? 1L << 1 : 0;
        value |= capabilities.SessionClose ? 1L << 2 : 0;
        value |= capabilities.TurnCancellation ? 1L << 3 : 0;
        value |= capabilities.ImagePromptParts ? 1L << 4 : 0;
        value |= capabilities.FilePromptParts ? 1L << 5 : 0;
        value |= capabilities.PermissionResponse ? 1L << 6 : 0;
        value |= capabilities.StructuredQuestionResponse ? 1L << 7 : 0;
        value |= capabilities.AgentConfigurationOptions ? 1L << 8 : 0;
        value |= capabilities.SessionRename ? 1L << 9 : 0;
        value |= capabilities.SessionFork ? 1L << 10 : 0;
        value |= capabilities.SessionDelete ? 1L << 11 : 0;
        return value;
    }

    private static ChatCapabilities Decode(long value) =>
        new(
            (value & (1L << 0)) != 0,
            (value & (1L << 1)) != 0,
            (value & (1L << 2)) != 0,
            (value & (1L << 3)) != 0,
            (value & (1L << 4)) != 0,
            (value & (1L << 5)) != 0,
            (value & (1L << 6)) != 0,
            (value & (1L << 7)) != 0,
            (value & (1L << 8)) != 0,
            (value & (1L << 9)) != 0,
            (value & (1L << 10)) != 0,
            (value & (1L << 11)) != 0);
}
