using Microsoft.Data.Sqlite;

namespace CodeKitchen.Storage.Sqlite;

public static class SqliteConnectionFactory
{
    public static SqliteConnection Open(string databasePath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);
        var connection = new SqliteConnection($"Data Source={databasePath};Cache=Shared;Default Timeout=10");
        connection.Open();
        using var pragmas = connection.CreateCommand();
        pragmas.CommandText = """
            PRAGMA journal_mode = WAL;
            PRAGMA foreign_keys = ON;
            PRAGMA busy_timeout = 5000;
            """;
        pragmas.ExecuteNonQuery();
        return connection;
    }
}
