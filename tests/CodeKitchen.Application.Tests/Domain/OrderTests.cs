using CodeKitchen.Application.Domain.Orders;
using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Orders;
using Xunit;

namespace CodeKitchen.Application.Tests.Domain;

public class OrderTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-13T09:00:00Z");

    [Fact]
    public void CreatePlanned_TrimsAndAcceptsSingleLine()
    {
        var created = Order.CreatePlanned("  Implement user authentication  ", Now);
        Assert.True(created.IsSuccess);
        Assert.Equal("Implement user authentication", created.Value!.Title);
        Assert.Equal(OrderStatus.Planned, created.Value.Status);
        Assert.Null(created.Value.BranchName);
        Assert.Null(created.Value.BaseRef);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void CreatePlanned_RejectsEmptyTitle(string title)
    {
        var created = Order.CreatePlanned(title, Now);
        Assert.False(created.IsSuccess);
        Assert.Equal(KitchenErrorCode.InvalidOrderState, created.Error!.Code);
    }

    [Fact]
    public void CreatePlanned_RejectsMultilineTitle()
    {
        var created = Order.CreatePlanned("line one\nline two", Now);
        Assert.False(created.IsSuccess);
    }

    [Fact]
    public void ReserveActivateFinish_Transitions()
    {
        var created = Order.CreatePlanned("Task", Now);
        var order = created.Value!;

        var reservation = order.RecordReservation("codekitchen/001-task", "main", Now);
        Assert.True(reservation.IsSuccess);
        Assert.Equal("codekitchen/001-task", order.BranchName);
        Assert.Equal("main", order.BaseRef);

        var activate = order.Activate(Now.AddMinutes(1));
        Assert.True(activate.IsSuccess);
        Assert.Equal(OrderStatus.Active, order.Status);
        Assert.Equal(Now.AddMinutes(1), order.StartedAt);
        Assert.Null(order.FinishedAt);

        var finish = order.Finish(OrderStatus.Served, Now.AddHours(1));
        Assert.True(finish.IsSuccess);
        Assert.Equal(OrderStatus.Served, order.Status);
        Assert.Equal(Now.AddHours(1), order.FinishedAt);
    }

    [Fact]
    public void Activate_RequiresReservedBranch()
    {
        var created = Order.CreatePlanned("Task", Now);
        var result = created.Value!.Activate(Now);
        Assert.False(result.IsSuccess);
        Assert.Equal(KitchenErrorCode.InvalidOrderState, result.Error!.Code);
    }

    [Fact]
    public void Activate_RejectsFromFinishedState()
    {
        var order = Order.CreatePlanned("Task", Now).Value!;
        order.RecordReservation("codekitchen/001-task", "main", Now);
        order.Activate(Now);
        order.Finish(OrderStatus.Abandoned, Now.AddHours(1));

        var result = order.Activate(Now.AddHours(2));
        Assert.False(result.IsSuccess);
    }

    [Fact]
    public void Finish_RejectsFromPlanned()
    {
        var order = Order.CreatePlanned("Task", Now).Value!;
        var result = order.Finish(OrderStatus.Served, Now);
        Assert.False(result.IsSuccess);
    }

    [Fact]
    public void RecordReservation_RejectsChangingBranch()
    {
        var order = Order.CreatePlanned("Task", Now).Value!;
        order.RecordReservation("codekitchen/001-task", "main", Now);
        var result = order.RecordReservation("codekitchen/001-other", "main", Now);
        Assert.False(result.IsSuccess);
        Assert.Equal("codekitchen/001-task", order.BranchName);
    }

    [Fact]
    public void RecordReservation_AllowsSameBranchRetry()
    {
        var order = Order.CreatePlanned("Task", Now).Value!;
        order.RecordReservation("codekitchen/001-task", "main", Now);
        var result = order.RecordReservation("codekitchen/001-task", "main", Now);
        Assert.True(result.IsSuccess);
    }
}
