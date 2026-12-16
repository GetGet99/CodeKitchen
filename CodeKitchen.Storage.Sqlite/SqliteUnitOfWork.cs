using CodeKitchen.Application.Abstractions.Persistence;
using Microsoft.Data.Sqlite;

namespace CodeKitchen.Storage.Sqlite;

public sealed class SqliteUnitOfWork : IUnitOfWork
{
    private readonly SqliteConnection _connection;
    private readonly SqliteTransaction? _transaction;
    private bool _committed;
    private bool _disposed;

    public SqliteUnitOfWork(SqliteConnection connection, bool readOnly)
    {
        _connection = connection;
        _transaction = readOnly ? null : connection.BeginTransaction();
        Kitchen = new Repositories.KitchenRepository(connection, _transaction);
        Orders = new Repositories.OrderRepository(connection, _transaction);
        Benches = new Repositories.BenchRepository(connection, _transaction);
        Operations = new Repositories.OperationRepository(connection, _transaction);
        ChatSessions = new Repositories.ChatSessionRepository(connection, _transaction);
    }

    public IKitchenRepository Kitchen { get; }

    public IOrderRepository Orders { get; }

    public IBenchRepository Benches { get; }

    public IOperationRepository Operations { get; }

    public IChatSessionRepository ChatSessions { get; }

    public Task CommitAsync(CancellationToken ct)
    {
        if (_transaction is null || _committed)
        {
            return Task.CompletedTask;
        }

        _transaction.Commit();
        _committed = true;
        return Task.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_transaction is not null && !_committed)
        {
            _transaction.Rollback();
        }

        _transaction?.Dispose();
        await _connection.DisposeAsync();
    }
}
