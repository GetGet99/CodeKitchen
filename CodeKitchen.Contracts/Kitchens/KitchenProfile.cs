namespace CodeKitchen.Contracts.Kitchens;

public sealed record KitchenProfile(
    long Id,
    string Name,
    string RepositoryRoot,
    string DefaultBaseRef,
    string SetupScript,
    int BenchWarningLimit,
    int BenchMaxLimit,
    string? BenchRoot);

public sealed record SaveKitchenSetupRequest(
    string DefaultBaseRef,
    string SetupScript,
    int BenchWarningLimit,
    int BenchMaxLimit,
    string? BenchRoot);
