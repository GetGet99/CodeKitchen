using CodeKitchen.Application.Domain.Operations;
using Xunit;

namespace CodeKitchen.Application.Tests.Domain;

public class OperationRecordTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-13T09:00:00Z");

    [Fact]
    public void New_StartsRunning()
    {
        var record = OperationRecord.New(OperationKind.BenchActivation, 3, 4, "/logs/1.log", null, Now);
        Assert.Equal(OperationState.Running, record.State);
        Assert.Equal(3, record.OrderNumber);
        Assert.Equal(4, record.BenchNumber);
        Assert.Equal("/logs/1.log", record.LogPath);
        Assert.Equal(Now, record.StartedAt);
        Assert.Null(record.FinishedAt);
    }

    [Fact]
    public void Succeed_SetsStateAndTail()
    {
        var record = OperationRecord.New(OperationKind.BenchRelease, null, 1, "/logs/1.log", null, Now);
        record.Succeed(Now.AddSeconds(5), "tail");
        Assert.Equal(OperationState.Succeeded, record.State);
        Assert.Equal(Now.AddSeconds(5), record.FinishedAt);
        Assert.Equal("tail", record.LogTail);
    }

    [Fact]
    public void Fail_SetsErrorFields()
    {
        var record = OperationRecord.New(OperationKind.BenchActivation, 2, 3, "/logs/1.log", "{}", Now);
        record.Fail("OperationFailed", "boom", Now.AddSeconds(5), "tail");
        Assert.Equal(OperationState.Failed, record.State);
        Assert.Equal("OperationFailed", record.ErrorCode);
        Assert.Equal("boom", record.ErrorMessage);
        Assert.Equal("{}", record.RecoveryJson);
    }

    [Fact]
    public void Interrupt_MarksInterrupted()
    {
        var record = OperationRecord.New(OperationKind.BenchActivation, 2, 3, "/logs/1.log", null, Now);
        record.Interrupt(Now.AddSeconds(10));
        Assert.Equal(OperationState.Interrupted, record.State);
        Assert.Equal(Now.AddSeconds(10), record.FinishedAt);
    }
}
