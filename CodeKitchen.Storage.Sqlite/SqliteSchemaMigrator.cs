using System.Reflection;
using Microsoft.Data.Sqlite;

namespace CodeKitchen.Storage.Sqlite;

public sealed class SqliteSchemaMigrator
{
    private readonly string _databasePath;
    private readonly string _resourcePrefix;
    private readonly int _maxSupportedVersion;

    public SqliteSchemaMigrator(string databasePath, string resourcePrefix, int maxSupportedVersion)
    {
        _databasePath = databasePath;
        _resourcePrefix = resourcePrefix;
        _maxSupportedVersion = maxSupportedVersion;
    }

    public void Migrate()
    {
        using var connection = SqliteConnectionFactory.Open(_databasePath);

        var current = ReadCurrentVersion(connection);
        if (current > _maxSupportedVersion)
        {
            throw new InvalidOperationException(
                $"The database schema version {current} is newer than this app supports ({_maxSupportedVersion}).");
        }

        var migrations = LoadMigrations();
        foreach (var migration in migrations.OrderBy(migration => migration.Version))
        {
            if (migration.Version <= current)
            {
                continue;
            }

            using var transaction = connection.BeginTransaction();
            try
            {
                using var command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = migration.Sql;
                command.ExecuteNonQuery();

                using var record = connection.CreateCommand();
                record.Transaction = transaction;
                record.CommandText = "INSERT INTO schema_migrations (version, applied_at) VALUES ($version, $appliedAt)";
                record.Parameters.AddWithValue("$version", migration.Version);
                record.Parameters.AddWithValue("$appliedAt", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                record.ExecuteNonQuery();

                transaction.Commit();
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        }
    }

    private long ReadCurrentVersion(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT COALESCE((SELECT MAX(version) FROM schema_migrations), 0)
            """;

        var tableExists = EnsureSchemaTable(connection);
        return tableExists ? (long)command.ExecuteScalar()! : 0;
    }

    private bool EnsureSchemaTable(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS schema_migrations (
                version    INTEGER PRIMARY KEY,
                applied_at INTEGER NOT NULL
            );
            """;
        command.ExecuteNonQuery();
        return true;
    }

    private List<(int Version, string Sql)> LoadMigrations()
    {
        var assembly = typeof(SqliteSchemaMigrator).Assembly;
        var prefix = $"{assembly.GetName().Name}.{_resourcePrefix}.";
        return assembly
            .GetManifestResourceNames()
            .Where(name => name.StartsWith(prefix, StringComparison.Ordinal) && name.EndsWith(".sql", StringComparison.Ordinal))
            .Select(name =>
            {
                var stem = name[prefix.Length..^4];
                var versionText = stem[..stem.IndexOf('_')];
                var version = int.Parse(versionText, System.Globalization.CultureInfo.InvariantCulture);
                using var stream = assembly.GetManifestResourceStream(name)!;
                using var reader = new StreamReader(stream);
                return (version, reader.ReadToEnd());
            })
            .ToList();
    }
}
