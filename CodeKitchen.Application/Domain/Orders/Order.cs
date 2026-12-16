using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Orders;

namespace CodeKitchen.Application.Domain.Orders;

public sealed class Order
{
    private Order(
        long number,
        string title,
        OrderStatus status,
        string? branchName,
        string? baseRef,
        DateTimeOffset createdAt,
        DateTimeOffset updatedAt,
        DateTimeOffset? startedAt,
        DateTimeOffset? finishedAt,
        string? diagnostic)
    {
        Number = number;
        Title = title;
        Status = status;
        BranchName = branchName;
        BaseRef = baseRef;
        CreatedAt = createdAt;
        UpdatedAt = updatedAt;
        StartedAt = startedAt;
        FinishedAt = finishedAt;
        Diagnostic = diagnostic;
    }

    public long Number { get; internal set; }

    public string Title { get; }

    public OrderStatus Status { get; private set; }

    public string? BranchName { get; private set; }

    public string? BaseRef { get; private set; }

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public DateTimeOffset? StartedAt { get; private set; }

    public DateTimeOffset? FinishedAt { get; private set; }

    public string? Diagnostic { get; private set; }

    public static Result<Order> CreatePlanned(string title, DateTimeOffset now)
    {
        var normalized = title.Trim();
        if (normalized.Length == 0)
        {
            return Result<Order>.Fail(KitchenErrorCode.InvalidOrderState, "Order title cannot be empty.");
        }

        if (normalized.Contains('\n') || normalized.Contains('\r'))
        {
            return Result<Order>.Fail(KitchenErrorCode.InvalidOrderState, "Order title must be a single line.");
        }

        return Result<Order>.Ok(new Order(0, normalized, OrderStatus.Planned, null, null, now, now, null, null, null));
    }

    public static Order Rehydrate(
        long number,
        string title,
        OrderStatus status,
        string? branchName,
        string? baseRef,
        DateTimeOffset createdAt,
        DateTimeOffset updatedAt,
        DateTimeOffset? startedAt,
        DateTimeOffset? finishedAt,
        string? diagnostic) =>
        new(number, title, status, branchName, baseRef, createdAt, updatedAt, startedAt, finishedAt, diagnostic);

    public Result RecordReservation(string branchName, string baseRef, DateTimeOffset now)
    {
        if (Status != OrderStatus.Planned)
        {
            return Result.Fail(KitchenErrorCode.InvalidOrderState, $"Order #{Number:D3} is {Status}; only a planned order can reserve a branch.");
        }

        if (BranchName is not null && !string.Equals(BranchName, branchName, StringComparison.Ordinal))
        {
            return Result.Fail(KitchenErrorCode.InvalidOrderState, $"Order #{Number:D3} already reserved branch '{BranchName}'.");
        }

        BranchName = branchName;
        BaseRef = baseRef;
        UpdatedAt = now;
        return Result.Ok();
    }

    public Result Activate(DateTimeOffset now)
    {
        if (!OrderLifecycle.CanTransition(Status, OrderStatus.Active))
        {
            return Result.Fail(KitchenErrorCode.InvalidOrderState, $"Order #{Number:D3} cannot start from {Status}.");
        }

        if (BranchName is null || BaseRef is null)
        {
            return Result.Fail(KitchenErrorCode.InvalidOrderState, $"Order #{Number:D3} has no reserved branch.");
        }

        Status = OrderStatus.Active;
        StartedAt ??= now;
        UpdatedAt = now;
        return Result.Ok();
    }

    public Result Finish(OrderStatus disposition, DateTimeOffset now)
    {
        if (!OrderLifecycle.CanTransition(Status, disposition))
        {
            return Result.Fail(KitchenErrorCode.InvalidOrderState, $"Order #{Number:D3} cannot finish as {disposition} from {Status}.");
        }

        Status = disposition;
        FinishedAt = now;
        UpdatedAt = now;
        return Result.Ok();
    }

    public void SetDiagnostic(string? diagnostic)
    {
        Diagnostic = string.IsNullOrWhiteSpace(diagnostic) ? null : diagnostic;
    }
}
