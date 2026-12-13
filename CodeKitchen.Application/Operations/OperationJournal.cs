using CodeKitchen.Application.Abstractions.Events;
using CodeKitchen.Application.Abstractions.Operations;
using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Application.Domain.Operations;
using CodeKitchen.Application.UseCases.Kitchens;
using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Events;

namespace CodeKitchen.Application.Operations;

public sealed class OperationJournal(
    IOperationLogStore logStore,
    IKitchenPathLayout pathLayout,
    KitchenContext context,
    IKitchenEventPublisher events,
    IClock clock) : IOperationJournal
{
    private const int TailBytes = 8192;

    public async Task<OperationHandle> BeginAsync(IUnitOfWork uow, OperationStart start, CancellationToken ct)
    {
        var record = OperationRecord.New(start.Kind, start.OrderNumber, start.BenchNumber, string.Empty, start.RecoveryJson, clock.UtcNow);
        var id = await uow.Operations.InsertAsync(record, ct);

        var logPath = pathLayout.OperationLogPath(context.KitchenId, id);
        record.Id = id;
        record.LogPath = logPath;
        await uow.Operations.UpdateAsync(record, ct);
        await logStore.AppendAsync(logPath, $"# operation {id} {start.Kind} at {record.StartedAt:O}", ct);

        return new OperationHandle(id, logPath);
    }

    public Task AppendAsync(OperationHandle handle, string line, CancellationToken ct) =>
        logStore.AppendAsync(handle.LogPath, line, ct);

    public async Task SucceedAsync(IUnitOfWork uow, OperationHandle handle, CancellationToken ct)
    {
        var record = await uow.Operations.GetAsync(handle.Id, ct);
        if (record is null)
        {
            return;
        }

        var tail = await logStore.ReadTailAsync(handle.LogPath, TailBytes, ct);
        record.Succeed(clock.UtcNow, tail);
        await uow.Operations.UpdateAsync(record, ct);
        events.Publish(new OperationChanged(handle.Id, clock.UtcNow));
    }

    public async Task FailAsync(IUnitOfWork uow, OperationHandle handle, KitchenError error, CancellationToken ct)
    {
        var record = await uow.Operations.GetAsync(handle.Id, ct);
        if (record is null)
        {
            return;
        }

        var tail = await logStore.ReadTailAsync(handle.LogPath, TailBytes, ct);
        record.Fail(error.Code.ToString(), error.Message, clock.UtcNow, tail);
        await uow.Operations.UpdateAsync(record, ct);
        events.Publish(new OperationChanged(handle.Id, clock.UtcNow));
    }
}
