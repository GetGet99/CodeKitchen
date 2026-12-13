namespace CodeKitchen.Contracts.Events;

public abstract record KitchenEvent(DateTimeOffset At);

public enum OrderChange
{
    Created,
    Started,
    Finished,
    Deleted
}

public enum BenchChange
{
    Created,
    Assigned,
    Released,
    Removed,
    HealthChanged
}

public sealed record OrderChanged(
    long OrderNumber,
    OrderChange Change,
    DateTimeOffset At) : KitchenEvent(At);

public sealed record BenchChanged(
    long BenchNumber,
    BenchChange Change,
    DateTimeOffset At) : KitchenEvent(At);

public sealed record OperationChanged(
    long OperationId,
    DateTimeOffset At) : KitchenEvent(At);

public sealed record KitchenReconciled(DateTimeOffset At) : KitchenEvent(At);
