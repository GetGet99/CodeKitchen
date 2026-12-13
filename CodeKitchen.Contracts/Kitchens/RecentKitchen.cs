namespace CodeKitchen.Contracts.Kitchens;

public sealed record RecentKitchen(
    long Id,
    string Name,
    string RepositoryRoot,
    DateTimeOffset LastOpenedAt);

public sealed record KitchenActivationRequest(long RequestedAtUnixMs);
