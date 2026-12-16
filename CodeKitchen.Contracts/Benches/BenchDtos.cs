namespace CodeKitchen.Contracts.Benches;

public enum BenchState
{
    Available,
    Preparing,
    Ready,
    Occupied
}

public enum BenchHealth
{
    Ok,
    Dirty,
    Missing,
    Broken
}

public sealed record BenchRef(long Number, string Path, BenchState State, BenchHealth Health);

public sealed record BenchInfo(
    long Number,
    BenchState State,
    BenchHealth Health,
    string Path,
    long? OrderNumber,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastPreparedAt,
    string? Diagnostic);

public sealed record BenchList(
    IReadOnlyList<BenchInfo> Benches,
    Orders.KitchenCapacity Capacity);

public sealed record BenchRemovalReport(IReadOnlyList<BenchRemovalResult> Results);

public sealed record BenchRemovalResult(long BenchNumber, bool Removed, Common.KitchenError? Error);

public sealed record BenchRemovalRequest(long BenchNumber, bool Force);
