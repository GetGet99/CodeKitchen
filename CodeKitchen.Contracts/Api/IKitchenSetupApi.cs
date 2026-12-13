using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Kitchens;

namespace CodeKitchen.Contracts.Api;

public interface IKitchenSetupApi
{
    Task<Result<KitchenProfile?>> GetProfileAsync(CancellationToken ct);

    Task<Result<KitchenProfile>> SaveSetupAsync(SaveKitchenSetupRequest request, CancellationToken ct);
}
