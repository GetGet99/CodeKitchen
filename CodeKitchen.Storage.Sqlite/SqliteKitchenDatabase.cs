using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.UseCases.Kitchens;

namespace CodeKitchen.Storage.Sqlite;

public sealed class SqliteKitchenDatabase : IKitchenDatabase
{
    public Task InitializeAsync(string databasePath, CancellationToken ct)
    {
        new SqliteSchemaMigrator(databasePath, "Migrations.Kitchen", 2).Migrate();
        return Task.CompletedTask;
    }
}
