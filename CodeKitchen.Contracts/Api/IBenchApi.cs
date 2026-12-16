using CodeKitchen.Contracts.Benches;
using CodeKitchen.Contracts.Common;

namespace CodeKitchen.Contracts.Api;

public interface IBenchApi
{
    Task<Result<BenchList>> GetAsync(CancellationToken ct);

    Task<Result<BenchInfo>> RecheckAsync(long benchNumber, CancellationToken ct);

    Task<Result> RemoveAsync(BenchRemovalRequest request);

    Task<Result> ReleaseOwnershipAsync(long benchNumber);

    Task<Result<BenchRemovalReport>> RemoveUnusedAsync();
}
