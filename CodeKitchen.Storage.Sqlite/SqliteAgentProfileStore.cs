using System.Text.Json;
using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Contracts.Agents;
using Microsoft.Data.Sqlite;

namespace CodeKitchen.Storage.Sqlite;

public sealed class SqliteAgentProfileStore(IKitchenPathLayout pathLayout) : IAgentProfileStore
{
    public Task<IReadOnlyList<AgentProfile>> ListAsync(CancellationToken ct)
    {
        EnsureInitialized();
        using var connection = SqliteConnectionFactory.Open(pathLayout.GlobalDatabasePath);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, display_name, executable_path, arguments_json
            FROM agent_profiles
            ORDER BY sort_order, display_name COLLATE NOCASE, id;
            """;

        var profiles = new List<AgentProfile>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            profiles.Add(ReadProfile(reader));
        }

        return Task.FromResult<IReadOnlyList<AgentProfile>>(profiles);
    }

    public Task<AgentProfile?> GetAsync(string id, CancellationToken ct)
    {
        EnsureInitialized();
        using var connection = SqliteConnectionFactory.Open(pathLayout.GlobalDatabasePath);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, display_name, executable_path, arguments_json
            FROM agent_profiles
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", id);
        using var reader = command.ExecuteReader();
        return Task.FromResult(reader.Read() ? ReadProfile(reader) : null);
    }

    public Task SaveAsync(AgentProfile profile, CancellationToken ct)
    {
        EnsureInitialized();
        var argumentsJson = JsonSerializer.Serialize(
            profile.Arguments.ToArray(),
            AgentProfileJsonContext.Default.StringArray);

        using var connection = SqliteConnectionFactory.Open(pathLayout.GlobalDatabasePath);
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO agent_profiles (id, display_name, executable_path, arguments_json, sort_order)
            VALUES (
                $id,
                $displayName,
                $executablePath,
                $argumentsJson,
                COALESCE((SELECT sort_order FROM agent_profiles WHERE id = $id),
                         (SELECT COALESCE(MAX(sort_order), -1) + 1 FROM agent_profiles))
            )
            ON CONFLICT(id) DO UPDATE SET
                display_name = excluded.display_name,
                executable_path = excluded.executable_path,
                arguments_json = excluded.arguments_json;
            """;
        command.Parameters.AddWithValue("$id", profile.Id);
        command.Parameters.AddWithValue("$displayName", profile.DisplayName);
        command.Parameters.AddWithValue("$executablePath", profile.ExecutablePath);
        command.Parameters.AddWithValue("$argumentsJson", argumentsJson);
        command.ExecuteNonQuery();
        transaction.Commit();
        return Task.CompletedTask;
    }

    public Task<bool> RemoveAsync(string id, CancellationToken ct)
    {
        EnsureInitialized();
        using var connection = SqliteConnectionFactory.Open(pathLayout.GlobalDatabasePath);
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM agent_profiles WHERE id = $id;";
        command.Parameters.AddWithValue("$id", id);
        return Task.FromResult(command.ExecuteNonQuery() == 1);
    }

    private static AgentProfile ReadProfile(SqliteDataReader reader)
    {
        var arguments = JsonSerializer.Deserialize(
            reader.GetString(3),
            AgentProfileJsonContext.Default.StringArray)
            ?? [];
        return new AgentProfile(reader.GetString(0), reader.GetString(1), reader.GetString(2), arguments);
    }

    private void EnsureInitialized() =>
        new SqliteSchemaMigrator(pathLayout.GlobalDatabasePath, "Migrations.Global", 3).Migrate();
}
