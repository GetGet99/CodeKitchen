using CodeKitchen.Application.Domain.Benches;
using CodeKitchen.Application.Domain.Kitchens;
using CodeKitchen.Application.Domain.Operations;
using CodeKitchen.Application.Domain.Orders;
using CodeKitchen.Contracts.Kitchens;
using CodeKitchen.Contracts.Agents;

namespace CodeKitchen.Application.Abstractions.Persistence;

public interface IUnitOfWorkFactory
{
    Task<IUnitOfWork> BeginAsync(bool readOnly, CancellationToken ct);
}

public interface IUnitOfWork : IAsyncDisposable
{
    IKitchenRepository Kitchen { get; }

    IOrderRepository Orders { get; }

    IBenchRepository Benches { get; }

    IOperationRepository Operations { get; }

    IChatSessionRepository ChatSessions { get; }

    Task CommitAsync(CancellationToken ct);
}

public interface IKitchenRepository
{
    Task<KitchenSetup?> GetSetupAsync(CancellationToken ct);

    Task SaveSetupAsync(KitchenSetup setup, CancellationToken ct);
}

public interface IOrderRepository
{
    Task<Order?> GetAsync(long orderNumber, CancellationToken ct);

    Task<Order?> GetByBranchAsync(string branchName, CancellationToken ct);

    Task<IReadOnlyList<Order>> ListAsync(CancellationToken ct);

    Task<long> InsertAsync(Order order, CancellationToken ct);

    Task UpdateAsync(Order order, CancellationToken ct);
}

public interface IBenchRepository
{
    Task<Bench?> GetAsync(long benchNumber, CancellationToken ct);

    Task<Bench?> GetByOrderAsync(long orderNumber, CancellationToken ct);

    Task<IReadOnlyList<Bench>> ListAsync(CancellationToken ct);

    Task<long> InsertAsync(Bench bench, CancellationToken ct);

    Task UpdateAsync(Bench bench, CancellationToken ct);

    Task DeleteAsync(long benchNumber, CancellationToken ct);
}

public interface IOperationRepository
{
    Task<long> InsertAsync(OperationRecord record, CancellationToken ct);

    Task UpdateAsync(OperationRecord record, CancellationToken ct);

    Task<OperationRecord?> GetAsync(long operationId, CancellationToken ct);

    Task<IReadOnlyList<OperationRecord>> ListRunningAsync(CancellationToken ct);

    Task MarkRunningInterruptedAsync(DateTimeOffset now, CancellationToken ct);
}

public interface IChatSessionRepository
{
    Task<ChatSessionRecord?> GetAsync(string sessionId, CancellationToken ct);

    Task<IReadOnlyList<ChatSessionRecord>> ListByOrderAsync(long orderNumber, CancellationToken ct);

    Task InsertAsync(ChatSessionRecord session, CancellationToken ct);

    Task UpdateAsync(ChatSessionRecord session, CancellationToken ct);
}

public interface IKitchenRegistry
{
    Task InitializeAsync(CancellationToken ct);

    Task<RegisteredKitchen> UpsertAsync(RepositoryIdentity identity, CancellationToken ct);

    Task<IReadOnlyList<RecentKitchen>> GetRecentAsync(int limit, CancellationToken ct);
}

public interface IAppSettingsStore
{
    Task<AppSettings> GetAsync(CancellationToken ct);

    Task SaveAsync(AppSettings settings, CancellationToken ct);
}

public interface IAgentProfileStore
{
    Task<IReadOnlyList<AgentProfile>> ListAsync(CancellationToken ct);

    Task<AgentProfile?> GetAsync(string id, CancellationToken ct);

    Task SaveAsync(AgentProfile profile, CancellationToken ct);

    Task<bool> RemoveAsync(string id, CancellationToken ct);
}

public interface IKitchenDatabase
{
    Task InitializeAsync(string databasePath, CancellationToken ct);
}
