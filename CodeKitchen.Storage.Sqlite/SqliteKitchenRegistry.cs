using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Kitchens;
using Microsoft.Data.Sqlite;

namespace CodeKitchen.Storage.Sqlite;

public sealed class SqliteKitchenRegistry(IKitchenPathLayout pathLayout) : IKitchenRegistry
{
    public Task InitializeAsync(CancellationToken ct)
    {
        new SqliteSchemaMigrator(pathLayout.GlobalDatabasePath, "Migrations.Global", 1).Migrate();
        return Task.CompletedTask;
    }

    public Task<RegisteredKitchen> UpsertAsync(RepositoryIdentity identity, CancellationToken ct)
    {
        using var connection = SqliteConnectionFactory.Open(pathLayout.GlobalDatabasePath);
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO kitchens (git_common_dir, repository_root, name, created_at, last_opened_at)
            VALUES ($gitCommonDir, $repositoryRoot, $name, $now, $now)
            ON CONFLICT(git_common_dir) DO UPDATE SET
                name = excluded.name,
                last_opened_at = excluded.last_opened_at
            RETURNING id, repository_root, name, git_common_dir;
            """;
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        command.Parameters.AddWithValue("$gitCommonDir", identity.GitCommonDir);
        command.Parameters.AddWithValue("$repositoryRoot", identity.RootPath);
        command.Parameters.AddWithValue("$name", Path.GetFileName(identity.RootPath.TrimEnd(Path.DirectorySeparatorChar)));
        command.Parameters.AddWithValue("$now", now);

        using var reader = command.ExecuteReader();
        if (!reader.Read())
        {
            throw new InvalidOperationException("The kitchen registry upsert returned no row.");
        }

        return Task.FromResult(new RegisteredKitchen(
            reader.GetInt64(0),
            reader.GetString(2),
            reader.GetString(1),
            reader.GetString(3)));
    }

    public Task<IReadOnlyList<RecentKitchen>> GetRecentAsync(int limit, CancellationToken ct)
    {
        using var connection = SqliteConnectionFactory.Open(pathLayout.GlobalDatabasePath);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, name, repository_root, last_opened_at
            FROM kitchens
            ORDER BY last_opened_at DESC
            LIMIT $limit;
            """;
        command.Parameters.AddWithValue("$limit", limit);

        var results = new List<RecentKitchen>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            results.Add(new RecentKitchen(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.GetString(2),
                DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(3))));
        }

        return Task.FromResult<IReadOnlyList<RecentKitchen>>(results);
    }
}
