using CodeKitchen.Application.Abstractions.Persistence;

namespace CodeKitchen.Storage.Sqlite;

public sealed class SqliteUnitOfWorkFactory(string databasePath) : IUnitOfWorkFactory
{
    public Task<IUnitOfWork> BeginAsync(bool readOnly, CancellationToken ct)
    {
        var connection = SqliteConnectionFactory.Open(databasePath);
        return Task.FromResult<IUnitOfWork>(new SqliteUnitOfWork(connection, readOnly));
    }
}
