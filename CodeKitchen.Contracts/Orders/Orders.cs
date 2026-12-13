namespace CodeKitchen.Contracts.Orders;

public enum OrderStatus
{
    Planned,
    Active,
    Paused,
    Served,
    Abandoned
}

public enum FinishDisposition
{
    Served,
    Abandoned
}

public sealed record CreateOrderRequest(string Title);

public sealed record StartOrderRequest(long OrderNumber, string? BaseRef);

public sealed record FinishOrderRequest(long OrderNumber, FinishDisposition Disposition);
