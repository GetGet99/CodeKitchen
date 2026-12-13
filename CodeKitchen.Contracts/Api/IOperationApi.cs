using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Events;
using CodeKitchen.Contracts.Kitchens;
using CodeKitchen.Contracts.Operations;

namespace CodeKitchen.Contracts.Api;

public interface IOperationApi
{
    Task<Result<OperationInfo>> GetAsync(long operationId, CancellationToken ct);
}

public interface IKitchenEvents
{
    IAsyncEnumerable<KitchenEvent> ReadAllAsync(CancellationToken ct);
}

public interface IKitchenActivationApi
{
    IAsyncEnumerable<KitchenActivationRequest> ReadAsync(CancellationToken ct);
}
