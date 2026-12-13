using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Contracts.Kitchens;
using Microsoft.Data.Sqlite;

namespace CodeKitchen.Storage.Sqlite;

public sealed class SqliteAppSettingsStore(IKitchenPathLayout pathLayout) : IAppSettingsStore
{
    public Task<AppSettings> GetAsync(CancellationToken ct)
    {
        using var connection = SqliteConnectionFactory.Open(pathLayout.GlobalDatabasePath);
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT key, value FROM app_settings;";

        var settings = new Dictionary<string, string>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            settings[reader.GetString(0)] = reader.GetString(1);
        }

        return Task.FromResult(new AppSettings(
            settings.GetValueOrDefault("editor_command"),
            settings.GetValueOrDefault("terminal_command")));
    }

    public Task SaveAsync(AppSettings settings, CancellationToken ct)
    {
        using var connection = SqliteConnectionFactory.Open(pathLayout.GlobalDatabasePath);
        using var transaction = connection.BeginTransaction();
        Upsert(connection, transaction, "editor_command", settings.EditorCommand);
        Upsert(connection, transaction, "terminal_command", settings.TerminalCommand);
        transaction.Commit();
        return Task.CompletedTask;
    }

    private static void Upsert(SqliteConnection connection, SqliteTransaction transaction, string key, string? value)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO app_settings (key, value) VALUES ($key, $value)
            ON CONFLICT(key) DO UPDATE SET value = excluded.value;
            """;
        command.Parameters.AddWithValue("$key", key);
        command.Parameters.AddWithValue("$value", value ?? string.Empty);
        command.ExecuteNonQuery();
    }
}
