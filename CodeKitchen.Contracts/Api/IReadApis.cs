using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Git;
using CodeKitchen.Contracts.Orders;

namespace CodeKitchen.Contracts.Api;

public interface ILogbookApi
{
    Task<Result<Logbook>> GetAsync(CancellationToken ct);
}

public interface IGitRefsApi
{
    Task<Result<RefCatalog>> GetAsync(CancellationToken ct);
}

public enum WorkspaceTarget
{
    Terminal,
    Editor,
    FileManager
}

public interface IWorkspaceApi
{
    Task<Result> OpenBenchAsync(long benchNumber, WorkspaceTarget target);

    Task<Result> OpenKitchenAsync(WorkspaceTarget target);
}
