using CodeKitchen.Contracts.Benches;
using CodeKitchen.Contracts.Common;

namespace CodeKitchen.Application.Domain.Benches;

public sealed class Bench
{
    private Bench(
        long number,
        string path,
        BenchState state,
        BenchHealth health,
        long? assignedOrderNumber,
        DateTimeOffset createdAt,
        DateTimeOffset? lastPreparedAt,
        DateTimeOffset? lastUsedAt,
        string? diagnostic)
    {
        Number = number;
        Path = path;
        State = state;
        Health = health;
        AssignedOrderNumber = assignedOrderNumber;
        CreatedAt = createdAt;
        LastPreparedAt = lastPreparedAt;
        LastUsedAt = lastUsedAt;
        Diagnostic = diagnostic;
    }

    public long Number { get; internal set; }

    public string Path { get; internal set; }

    public BenchState State { get; private set; }

    public BenchHealth Health { get; private set; }

    public long? AssignedOrderNumber { get; private set; }

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset? LastPreparedAt { get; private set; }

    public DateTimeOffset? LastUsedAt { get; private set; }

    public string? Diagnostic { get; private set; }

    public static Bench NewAvailable(DateTimeOffset now) =>
        new(0, string.Empty, BenchState.Available, BenchHealth.Ok, null, now, null, null, null);

    public static Bench Rehydrate(
        long number,
        string path,
        BenchState state,
        BenchHealth health,
        long? assignedOrderNumber,
        DateTimeOffset createdAt,
        DateTimeOffset? lastPreparedAt,
        DateTimeOffset? lastUsedAt,
        string? diagnostic) =>
        new(number, path, state, health, assignedOrderNumber, createdAt, lastPreparedAt, lastUsedAt, diagnostic);

    public Result Assign(long orderNumber, DateTimeOffset now)
    {
        if (State != BenchState.Available || AssignedOrderNumber is not null)
        {
            return Result.Fail(KitchenErrorCode.BenchBusy, $"Bench {Number:D2} is {State} and cannot be assigned.");
        }

        if (Health != BenchHealth.Ok)
        {
            return Result.Fail(KitchenErrorCode.BenchDirty, $"Bench {Number:D2} is {Health} and cannot be used.");
        }

        State = BenchState.Preparing;
        AssignedOrderNumber = orderNumber;
        Diagnostic = null;
        _ = now;
        return Result.Ok();
    }

    public Result MarkPreparing(long orderNumber, DateTimeOffset now)
    {
        if (AssignedOrderNumber is not null && AssignedOrderNumber != orderNumber)
        {
            return Result.Fail(KitchenErrorCode.BenchBusy, $"Bench {Number:D2} is assigned to another order.");
        }

        AssignedOrderNumber = orderNumber;
        State = BenchState.Preparing;
        _ = now;
        return Result.Ok();
    }

    public Result MarkReady(DateTimeOffset now)
    {
        if (State != BenchState.Preparing)
        {
            return Result.Fail(KitchenErrorCode.InvalidOrderState, $"Bench {Number:D2} is {State}; a preparing bench was expected.");
        }

        State = BenchState.Ready;
        LastPreparedAt = now;
        return Result.Ok();
    }

    public Result Occupy(DateTimeOffset now)
    {
        if (State is not (BenchState.Ready or BenchState.Preparing))
        {
            return Result.Fail(KitchenErrorCode.InvalidOrderState, $"Bench {Number:D2} is {State}; a prepared bench was expected.");
        }

        State = BenchState.Occupied;
        LastUsedAt = now;
        return Result.Ok();
    }

    public void Release(DateTimeOffset now)
    {
        State = BenchState.Available;
        AssignedOrderNumber = null;
        Health = BenchHealth.Ok;
        Diagnostic = null;
        LastUsedAt = now;
    }

    public void MarkHealth(BenchHealth health, string? diagnostic)
    {
        Health = health;
        Diagnostic = health == BenchHealth.Ok ? null : diagnostic;
    }

    public void SetPath(string path) => Path = path;

    public void RemoveReservation() => AssignedOrderNumber = null;
}
