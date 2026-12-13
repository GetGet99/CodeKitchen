using CodeKitchen.Contracts.Orders;

namespace CodeKitchen.Application.Domain.Orders;

public static class OrderLifecycle
{
    public static bool CanTransition(OrderStatus from, OrderStatus to) => (from, to) switch
    {
        (OrderStatus.Planned, OrderStatus.Active) => true,
        (OrderStatus.Active, OrderStatus.Served) => true,
        (OrderStatus.Active, OrderStatus.Abandoned) => true,
        (OrderStatus.Planned, OrderStatus.Abandoned) => true,
        (OrderStatus.Active, OrderStatus.Paused) => false,
        (OrderStatus.Paused, OrderStatus.Active) => false,
        _ => false
    };

    public static bool IsCooking(OrderStatus status) => status is OrderStatus.Active or OrderStatus.Paused;

    public static bool IsFinished(OrderStatus status) => status is OrderStatus.Served or OrderStatus.Abandoned;
}
