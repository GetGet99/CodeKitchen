using CodeKitchen.Application.Domain.Benches;
using CodeKitchen.Contracts.Benches;
using CodeKitchen.Contracts.Common;
using Xunit;

namespace CodeKitchen.Application.Tests.Domain;

public class BenchTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-13T09:00:00Z");

    [Fact]
    public void NewAvailable_IsAvailableAndOk()
    {
        var bench = Bench.NewAvailable(Now);
        Assert.Equal(BenchState.Available, bench.State);
        Assert.Equal(BenchHealth.Ok, bench.Health);
        Assert.Null(bench.AssignedOrderNumber);
        Assert.Null(bench.Diagnostic);
    }

    [Fact]
    public void Assign_ReservesForOrder()
    {
        var bench = Bench.NewAvailable(Now);
        bench.SetPath("/tmp/bench");
        var result = bench.Assign(5, Now);
        Assert.True(result.IsSuccess);
        Assert.Equal(BenchState.Preparing, bench.State);
        Assert.Equal(5, bench.AssignedOrderNumber);
    }

    [Fact]
    public void Assign_RejectsDirtyBench()
    {
        var bench = Bench.NewAvailable(Now);
        bench.MarkHealth(BenchHealth.Dirty, "uncommitted changes");
        var result = bench.Assign(5, Now);
        Assert.False(result.IsSuccess);
        Assert.Equal(KitchenErrorCode.BenchDirty, result.Error!.Code);
    }

    [Fact]
    public void Assign_RejectsAlreadyAssignedBench()
    {
        var bench = Bench.NewAvailable(Now);
        bench.Assign(5, Now);
        var result = bench.Assign(6, Now);
        Assert.False(result.IsSuccess);
        Assert.Equal(KitchenErrorCode.BenchBusy, result.Error!.Code);
    }

    [Fact]
    public void MarkReady_ThenOccupy_Transitions()
    {
        var bench = Bench.NewAvailable(Now);
        bench.Assign(5, Now);
        Assert.True(bench.MarkReady(Now).IsSuccess);
        Assert.Equal(BenchState.Ready, bench.State);
        Assert.Equal(Now, bench.LastPreparedAt);

        Assert.True(bench.Occupy(Now.AddMinutes(1)).IsSuccess);
        Assert.Equal(BenchState.Occupied, bench.State);
        Assert.Equal(Now.AddMinutes(1), bench.LastUsedAt);
    }

    [Fact]
    public void MarkReady_RejectsOccupiedBench()
    {
        var bench = Bench.NewAvailable(Now);
        bench.Assign(5, Now);
        bench.MarkReady(Now);
        bench.Occupy(Now);
        var result = bench.MarkReady(Now);
        Assert.False(result.IsSuccess);
    }

    [Fact]
    public void Occupy_RejectsAvailableBench()
    {
        var bench = Bench.NewAvailable(Now);
        var result = bench.Occupy(Now);
        Assert.False(result.IsSuccess);
    }

    [Fact]
    public void Release_ReturnsToAvailableOk()
    {
        var bench = Bench.NewAvailable(Now);
        bench.Assign(5, Now);
        bench.MarkReady(Now);
        bench.Occupy(Now);
        bench.MarkHealth(BenchHealth.Dirty, "diagnostic");

        bench.Release(Now.AddHours(1));
        Assert.Equal(BenchState.Available, bench.State);
        Assert.Equal(BenchHealth.Ok, bench.Health);
        Assert.Null(bench.AssignedOrderNumber);
        Assert.Null(bench.Diagnostic);
    }

    [Fact]
    public void MarkHealth_OkClearsDiagnostic()
    {
        var bench = Bench.NewAvailable(Now);
        bench.MarkHealth(BenchHealth.Missing, "gone");
        Assert.Equal(BenchHealth.Missing, bench.Health);
        Assert.Equal("gone", bench.Diagnostic);

        bench.MarkHealth(BenchHealth.Ok, null);
        Assert.Equal(BenchHealth.Ok, bench.Health);
        Assert.Null(bench.Diagnostic);
    }

    [Fact]
    public void Lifecycle_IsSelectableOnlyWhenAvailableAndOk()
    {
        Assert.True(BenchLifecycle.IsSelectable(BenchState.Available, BenchHealth.Ok));
        Assert.False(BenchLifecycle.IsSelectable(BenchState.Preparing, BenchHealth.Ok));
        Assert.False(BenchLifecycle.IsSelectable(BenchState.Ready, BenchHealth.Ok));
        Assert.False(BenchLifecycle.IsSelectable(BenchState.Occupied, BenchHealth.Ok));
        Assert.False(BenchLifecycle.IsSelectable(BenchState.Available, BenchHealth.Dirty));
        Assert.False(BenchLifecycle.IsSelectable(BenchState.Available, BenchHealth.Missing));
        Assert.False(BenchLifecycle.IsSelectable(BenchState.Available, BenchHealth.Broken));
    }
}
