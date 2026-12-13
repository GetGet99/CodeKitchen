using CodeKitchen.Application.Domain.Orders;
using CodeKitchen.Contracts.Orders;
using Xunit;

namespace CodeKitchen.Application.Tests.Domain;

public class OrderLifecycleTests
{
    [Theory]
    [InlineData(OrderStatus.Planned, OrderStatus.Active, true)]
    [InlineData(OrderStatus.Active, OrderStatus.Served, true)]
    [InlineData(OrderStatus.Active, OrderStatus.Abandoned, true)]
    [InlineData(OrderStatus.Planned, OrderStatus.Abandoned, true)]
    [InlineData(OrderStatus.Planned, OrderStatus.Served, false)]
    [InlineData(OrderStatus.Served, OrderStatus.Active, false)]
    [InlineData(OrderStatus.Served, OrderStatus.Abandoned, false)]
    [InlineData(OrderStatus.Abandoned, OrderStatus.Served, false)]
    [InlineData(OrderStatus.Active, OrderStatus.Paused, false)]
    [InlineData(OrderStatus.Paused, OrderStatus.Active, false)]
    [InlineData(OrderStatus.Active, OrderStatus.Active, false)]
    public void CanTransition_MatchesV0StateMachine(OrderStatus from, OrderStatus to, bool expected) =>
        Assert.Equal(expected, OrderLifecycle.CanTransition(from, to));

    [Theory]
    [InlineData(OrderStatus.Active, true)]
    [InlineData(OrderStatus.Paused, true)]
    [InlineData(OrderStatus.Planned, false)]
    [InlineData(OrderStatus.Served, false)]
    [InlineData(OrderStatus.Abandoned, false)]
    public void IsCooking_Matches(OrderStatus status, bool expected) =>
        Assert.Equal(expected, OrderLifecycle.IsCooking(status));

    [Theory]
    [InlineData(OrderStatus.Served, true)]
    [InlineData(OrderStatus.Abandoned, true)]
    [InlineData(OrderStatus.Active, false)]
    [InlineData(OrderStatus.Planned, false)]
    public void IsFinished_Matches(OrderStatus status, bool expected) =>
        Assert.Equal(expected, OrderLifecycle.IsFinished(status));
}
