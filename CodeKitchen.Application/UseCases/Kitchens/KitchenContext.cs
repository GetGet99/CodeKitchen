using CodeKitchen.Application.Abstractions.Platform;

namespace CodeKitchen.Application.UseCases.Kitchens;

public sealed record KitchenContext(
    long KitchenId,
    string KitchenName,
    string RepositoryRoot,
    string GitCommonDir,
    string DatabasePath,
    string DefaultBenchRoot,
    string LogRoot,
    IKitchenInstanceLease Lease);
