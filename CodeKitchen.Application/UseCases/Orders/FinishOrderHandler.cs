using CodeKitchen.Application.Abstractions.Events;
using CodeKitchen.Application.Abstractions.Chat;
using CodeKitchen.Application.Abstractions.Git;
using CodeKitchen.Application.Abstractions.Operations;
using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Application.Domain.Benches;
using CodeKitchen.Application.Domain.Operations;
using CodeKitchen.Application.Domain.Orders;
using CodeKitchen.Application.Mapping;
using CodeKitchen.Application.UseCases.Benches;
using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Events;
using CodeKitchen.Contracts.Orders;
using CodeKitchen.Contracts.Benches;

namespace CodeKitchen.Application.UseCases.Orders;

public sealed class FinishOrderHandler(
    IUnitOfWorkFactory unitOfWorkFactory,
    IGitBranches branches,
    IGitWorktrees worktrees,
    IOperationJournal journal,
    IKitchenEventPublisher events,
    IClock clock,
    IFileSystem fileSystem,
    BenchSafetyChecker safetyChecker,
    IGitMutationGate mutationGate,
    IOrderChatLifecycleGuard chatLifecycleGuard)
{
    public async Task<Result<OrderDetail>> ExecuteAsync(FinishOrderRequest request)
    {
        using var gate = await mutationGate.EnterAsync(CancellationToken.None);
        var ct = CancellationToken.None;
        var chatGuardResult = await chatLifecycleGuard.AcquireFinishGuardAsync(request.OrderNumber, ct);
        if (!chatGuardResult.IsSuccess)
        {
            return Result<OrderDetail>.Fail(chatGuardResult.Error!);
        }

        await using var chatGuard = chatGuardResult.Value!;

        var readResult = await LoadAsync(request.OrderNumber, ct);
        if (!readResult.IsSuccess)
        {
            return Result<OrderDetail>.Fail(readResult.Error!);
        }

        var (order, bench) = readResult.Value!;
        var target = request.Disposition == FinishDisposition.Served ? OrderStatus.Served : OrderStatus.Abandoned;

        if (order.Status == OrderStatus.Planned)
        {
            if (bench is not null)
            {
                return Result<OrderDetail>.Fail(
                    KitchenErrorCode.BenchBusy,
                    $"Order #{order.Number:D3} still has a reserved bench.",
                    null,
                    "Retry the start or release the bench before abandoning the order.");
            }

            return await FinishWithoutBenchAsync(order, target, ct);
        }

        if (order.Status is not (OrderStatus.Active or OrderStatus.Paused) || bench is null)
        {
            return Result<OrderDetail>.Fail(
                KitchenErrorCode.InvalidOrderState,
                $"Order #{order.Number:D3} is {order.Status} and cannot be finished.");
        }

        var preflight = await safetyChecker.CheckFinishAsync(order, bench, ct);
        if (!preflight.IsSuccess)
        {
            return Result<OrderDetail>.Fail(preflight.Error!);
        }

        OperationHandle operation;
        await using (var start = await unitOfWorkFactory.BeginAsync(false, ct))
        {
            operation = await journal.BeginAsync(
                start,
                new OperationStart(OperationKind.BenchRelease, order.Number, bench.Number, null),
                ct);
            await start.CommitAsync(ct);
        }

        OrderDetail detail;
        await using (var finish = await unitOfWorkFactory.BeginAsync(false, ct))
        {
            var freshOrder = await finish.Orders.GetAsync(order.Number, ct);
            var freshBench = await finish.Benches.GetAsync(bench.Number, ct);
            if (freshOrder is null || freshBench is null)
            {
                return await FailAsync(operation, new KitchenError(KitchenErrorCode.OrderNotFound, "The order or bench disappeared.", null, null, operation.Id));
            }

            var finished = freshOrder.Finish(target, clock.UtcNow);
            if (!finished.IsSuccess)
            {
                return await FailAsync(operation, new KitchenError(finished.Error!.Code, finished.Error.Message, null, null, operation.Id));
            }

            freshBench.Release(clock.UtcNow);
            await finish.Orders.UpdateAsync(freshOrder, ct);
            await finish.Benches.UpdateAsync(freshBench, ct);
            await journal.SucceedAsync(finish, operation, ct);
            await finish.CommitAsync(ct);
            detail = OrderMapping.ToDetail(freshOrder, null);
        }

        await DetachBestEffortAsync(bench, operation, ct);

        events.Publish(new OrderChanged(order.Number, OrderChange.Finished, clock.UtcNow));
        events.Publish(new BenchChanged(bench.Number, BenchChange.Released, clock.UtcNow));
        return Result<OrderDetail>.Ok(detail);
    }

    public async Task<Result<OrderDetail>> AbandonAndDiscardAsync(long orderNumber)
    {
        using var gate = await mutationGate.EnterAsync(CancellationToken.None);
        var ct = CancellationToken.None;
        var chatGuardResult = await chatLifecycleGuard.AcquireFinishGuardAsync(orderNumber, ct);
        if (!chatGuardResult.IsSuccess)
        {
            return Result<OrderDetail>.Fail(chatGuardResult.Error!);
        }

        await using var chatGuard = chatGuardResult.Value!;

        var readResult = await LoadAsync(orderNumber, ct);
        if (!readResult.IsSuccess)
        {
            return Result<OrderDetail>.Fail(readResult.Error!);
        }

        var (order, bench) = readResult.Value!;
        if (order.Status is not (OrderStatus.Active or OrderStatus.Paused) || bench is null)
        {
            return Result<OrderDetail>.Fail(
                KitchenErrorCode.InvalidOrderState,
                $"Order #{order.Number:D3} is {order.Status} and cannot be abandoned with discard.");
        }

        if (!fileSystem.DirectoryExists(bench.Path))
        {
            return Result<OrderDetail>.Fail(KitchenErrorCode.BenchMissing, $"Bench {bench.Number:D2} is missing on disk.");
        }

        var preflight = await safetyChecker.CheckDiscardAsync(order, bench, ct);
        if (!preflight.IsSuccess)
        {
            return Result<OrderDetail>.Fail(preflight.Error!);
        }

        OperationHandle operation;
        await using (var start = await unitOfWorkFactory.BeginAsync(false, ct))
        {
            operation = await journal.BeginAsync(
                start,
                new OperationStart(OperationKind.BenchRelease, order.Number, bench.Number, null),
                ct);
            await start.CommitAsync(ct);
        }

        await journal.AppendAsync(operation, "# abandoning with discard", ct);
        var discard = await worktrees.DiscardChangesAsync(bench.Path);
        if (!discard.Success)
        {
            return await FailAsync(
                operation,
                new KitchenError(
                    KitchenErrorCode.OperationFailed,
                    "Could not discard bench changes.",
                    string.IsNullOrWhiteSpace(discard.StandardError) ? discard.StandardOutput : discard.StandardError,
                    "Resolve the git error, then retry.",
                    operation.Id));
        }

        var afterDiscard = await safetyChecker.CheckDiscardAsync(order, bench, ct);
        if (!afterDiscard.IsSuccess)
        {
            return await FailAsync(operation, afterDiscard.Error! with { OperationId = operation.Id });
        }

        OrderDetail detail;
        await using (var finish = await unitOfWorkFactory.BeginAsync(false, ct))
        {
            var freshOrder = await finish.Orders.GetAsync(order.Number, ct);
            var freshBench = await finish.Benches.GetAsync(bench.Number, ct);
            if (freshOrder is null || freshBench is null)
            {
                return await FailAsync(operation, new KitchenError(KitchenErrorCode.OrderNotFound, "The order or bench disappeared.", null, null, operation.Id));
            }

            var finished = freshOrder.Finish(OrderStatus.Abandoned, clock.UtcNow);
            if (!finished.IsSuccess)
            {
                return await FailAsync(operation, new KitchenError(finished.Error!.Code, finished.Error.Message, null, null, operation.Id));
            }

            freshBench.Release(clock.UtcNow);
            await finish.Orders.UpdateAsync(freshOrder, ct);
            await finish.Benches.UpdateAsync(freshBench, ct);
            await journal.SucceedAsync(finish, operation, ct);
            await finish.CommitAsync(ct);
            detail = OrderMapping.ToDetail(freshOrder, null);
        }

        await DetachBestEffortAsync(bench, operation, ct);
        events.Publish(new OrderChanged(order.Number, OrderChange.Finished, clock.UtcNow));
        events.Publish(new BenchChanged(bench.Number, BenchChange.Released, clock.UtcNow));
        return Result<OrderDetail>.Ok(detail);
    }

    private async Task<Result<OrderDetail>> FinishWithoutBenchAsync(Order order, OrderStatus target, CancellationToken ct)
    {
        OperationHandle operation;
        await using (var start = await unitOfWorkFactory.BeginAsync(false, ct))
        {
            operation = await journal.BeginAsync(
                start,
                new OperationStart(OperationKind.BenchRelease, order.Number, null, null),
                ct);
            await start.CommitAsync(ct);
        }

        await using (var finish = await unitOfWorkFactory.BeginAsync(false, ct))
        {
            var freshOrder = await finish.Orders.GetAsync(order.Number, ct);
            if (freshOrder is null)
            {
                return await FailAsync(operation, new KitchenError(KitchenErrorCode.OrderNotFound, "The order disappeared.", null, null, operation.Id));
            }

            var finished = freshOrder.Finish(target, clock.UtcNow);
            if (!finished.IsSuccess)
            {
                return await FailAsync(operation, new KitchenError(finished.Error!.Code, finished.Error.Message, null, null, operation.Id));
            }

            await finish.Orders.UpdateAsync(freshOrder, ct);
            await journal.SucceedAsync(finish, operation, ct);
            await finish.CommitAsync(ct);

            events.Publish(new OrderChanged(order.Number, OrderChange.Finished, clock.UtcNow));
            return Result<OrderDetail>.Ok(OrderMapping.ToDetail(freshOrder, null));
        }
    }

    private async Task<Result<(Order, Bench?)>> LoadAsync(long orderNumber, CancellationToken ct)
    {
        await using var uow = await unitOfWorkFactory.BeginAsync(true, ct);
        if (await uow.Kitchen.GetSetupAsync(ct) is null)
        {
            return Result<(Order, Bench?)>.Fail(KitchenErrorCode.SetupRequired, "Finish kitchen setup first.");
        }

        var order = await uow.Orders.GetAsync(orderNumber, ct);
        if (order is null)
        {
            return Result<(Order, Bench?)>.Fail(KitchenErrorCode.OrderNotFound, $"Order #{orderNumber:D3} does not exist.");
        }

        var bench = await uow.Benches.GetByOrderAsync(orderNumber, ct);
        return Result<(Order, Bench?)>.Ok((order, bench));
    }

    private async Task DetachBestEffortAsync(Bench bench, OperationHandle operation, CancellationToken ct)
    {
        if (!fileSystem.DirectoryExists(bench.Path))
        {
            return;
        }

        var detached = await branches.DetachAsync(bench.Path);
        await journal.AppendAsync(operation, $"# detach: {detached.DisplayCommandLine}", ct);
        if (detached.Success)
        {
            return;
        }

        await using var uow = await unitOfWorkFactory.BeginAsync(false, ct);
        var fresh = await uow.Benches.GetAsync(bench.Number, ct);
        if (fresh is not null)
        {
            fresh.MarkHealth(BenchHealth.Dirty, $"Could not detach HEAD: {detached.StandardError}");
            await uow.Benches.UpdateAsync(fresh, ct);
            await uow.CommitAsync(ct);
            events.Publish(new BenchChanged(fresh.Number, BenchChange.HealthChanged, clock.UtcNow));
        }
    }

    private async Task<Result<OrderDetail>> FailAsync(OperationHandle operation, KitchenError error)
    {
        var ct = CancellationToken.None;
        await using var fail = await unitOfWorkFactory.BeginAsync(false, ct);
        await journal.FailAsync(fail, operation, error, ct);
        await fail.CommitAsync(ct);
        return Result<OrderDetail>.Fail(error);
    }
}
