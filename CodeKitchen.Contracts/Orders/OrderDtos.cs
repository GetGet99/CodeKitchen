using CodeKitchen.Contracts.Benches;

namespace CodeKitchen.Contracts.Orders;

public sealed record BenchRef(long Number, string Path, BenchState State, BenchHealth Health);

public sealed record OrderCard(
    long Number,
    string Title,
    OrderStatus Status,
    string? BranchName,
    string? BaseRef,
    BenchRef? Bench,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt);

public sealed record OrderDetail(
    long Number,
    string Title,
    OrderStatus Status,
    string? BranchName,
    string? BaseRef,
    BenchInfo? Bench,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt);

public sealed record KitchenCapacity(
    int OwnedBenches,
    int AvailableBenches,
    int WarningLimit,
    int MaxLimit);

public sealed record OrderBoard(
    IReadOnlyList<OrderCard> Active,
    IReadOnlyList<OrderCard> Planned,
    KitchenCapacity Capacity);

public sealed record Logbook(IReadOnlyList<OrderCard> Finished);
