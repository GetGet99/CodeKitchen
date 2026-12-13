using System.Text.Json;
using CodeKitchen.Application.Abstractions.Events;
using CodeKitchen.Application.Abstractions.Git;
using CodeKitchen.Application.Abstractions.Operations;
using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Application.Domain.Benches;
using CodeKitchen.Application.Domain.Kitchens;
using CodeKitchen.Application.Domain.Operations;
using CodeKitchen.Application.Domain.Orders;
using CodeKitchen.Application.Mapping;
using CodeKitchen.Application.UseCases.Benches;
using CodeKitchen.Application.UseCases.Git;
using CodeKitchen.Application.UseCases.Kitchens;
using CodeKitchen.Contracts.Benches;
using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Events;
using CodeKitchen.Contracts.Orders;

namespace CodeKitchen.Application.UseCases.Orders;

public sealed class StartOrderHandler(
    IUnitOfWorkFactory unitOfWorkFactory,
    IGitProbe probe,
    IGitBranches branches,
    IGitWorktrees worktrees,
    IOperationJournal journal,
    IKitchenEventPublisher events,
    IClock clock,
    IKitchenPathLayout pathLayout,
    IFileSystem fileSystem,
    IShellRunner shellRunner,
    BaseRefResolver baseRefResolver,
    BenchSafetyChecker safetyChecker,
    IGitMutationGate mutationGate,
    KitchenContext context)
{
    public async Task<Result<OrderDetail>> ExecuteAsync(StartOrderRequest request)
    {
        using var gate = await mutationGate.EnterAsync(CancellationToken.None);
        var ct = CancellationToken.None;

        KitchenSetup? setup;
        Order? order;
        IReadOnlyList<Bench> benches;
        IReadOnlyList<Order> allOrders;

        await using (var read = await unitOfWorkFactory.BeginAsync(true, ct))
        {
            setup = await read.Kitchen.GetSetupAsync(ct);
            if (setup is null)
            {
                return Result<OrderDetail>.Fail(KitchenErrorCode.SetupRequired, "Finish kitchen setup first.");
            }

            order = await read.Orders.GetAsync(request.OrderNumber, ct);
            if (order is null)
            {
                return Result<OrderDetail>.Fail(KitchenErrorCode.OrderNotFound, $"Order #{request.OrderNumber:D3} does not exist.");
            }

            if (order.Status != OrderStatus.Planned)
            {
                return Result<OrderDetail>.Fail(
                    KitchenErrorCode.InvalidOrderState,
                    $"Order #{order.Number:D3} is {order.Status}; only a planned order can start.");
            }

            benches = await read.Benches.ListAsync(ct);
            allOrders = await read.Orders.ListAsync(ct);
        }

        var localBranches = await probe.ListLocalBranchesAsync(ct);
        var branchName = order.BranchName;
        if (branchName is null)
        {
            branchName = OrderBranchName.Generate(
                order.Number,
                order.Title,
                candidate => localBranches.Contains(candidate, StringComparer.Ordinal) ||
                             allOrders.Any(other => other.Number != order.Number && other.BranchName == candidate));
        }

        var baseRefResult = await baseRefResolver.ValidateAsync(order.BaseRef ?? request.BaseRef ?? setup.DefaultBaseRef, ct);
        if (!baseRefResult.IsSuccess)
        {
            return Result<OrderDetail>.Fail(baseRefResult.Error!);
        }

        var baseRef = baseRefResult.Value!;
        var worktreeList = await probe.ListWorktreesAsync(ct);

        Bench? bench;
        var newBench = false;
        var reserved = benches.FirstOrDefault(candidate => candidate.AssignedOrderNumber == order.Number);
        if (reserved is not null)
        {
            if (reserved.State is not (BenchState.Preparing or BenchState.Ready))
            {
                return Result<OrderDetail>.Fail(
                    KitchenErrorCode.BenchBusy,
                    $"Bench {reserved.Number:D2} is {reserved.State} for order #{order.Number:D3}.");
            }

            bench = reserved;
        }
        else
        {
            bench = benches
                .Where(candidate => candidate.State == BenchState.Available &&
                                    candidate.Health == BenchHealth.Ok &&
                                    fileSystem.DirectoryExists(candidate.Path))
                .OrderBy(candidate => candidate.Number)
                .FirstOrDefault();

            if (bench is null)
            {
                if (benches.Count >= setup.BenchMaxLimit)
                {
                    return Result<OrderDetail>.Fail(
                        KitchenErrorCode.BenchLimitReached,
                        $"The kitchen has reached its maximum of {setup.BenchMaxLimit} benches.",
                        null,
                        "Serve or abandon an order, or remove an unused bench, then retry.");
                }

                bench = Bench.NewAvailable(clock.UtcNow);
                newBench = true;
            }
        }

        var branchExists = localBranches.Contains(branchName, StringComparer.Ordinal);
        if (branchExists)
        {
            var allowedPath = newBench ? null : bench.Path;
            var checkoutCheck = await safetyChecker.CheckBranchNotCheckedOutElsewhereAsync(branchName, allowedPath, ct);
            if (!checkoutCheck.IsSuccess)
            {
                return Result<OrderDetail>.Fail(checkoutCheck.Error!);
            }
        }

        string benchPath;
        OperationHandle operation;
        var now = clock.UtcNow;

        await using (var write = await unitOfWorkFactory.BeginAsync(false, ct))
        {
            if (newBench)
            {
                var insertedId = await write.Benches.InsertAsync(bench, ct);
                bench.Number = insertedId;
                benchPath = pathLayout.BenchPath(context.KitchenId, insertedId, setup.BenchRoot);
                if (fileSystem.DirectoryExists(benchPath))
                {
                    return Result<OrderDetail>.Fail(
                        KitchenErrorCode.BenchBusy,
                        $"Bench path '{benchPath}' already exists.",
                        null,
                        "Remove or rename the existing directory, then retry.");
                }

                bench.SetPath(benchPath);
            }
            else
            {
                benchPath = bench.Path;
            }

            var prepare = bench.MarkPreparing(order.Number, now);
            if (!prepare.IsSuccess)
            {
                return Result<OrderDetail>.Fail(prepare.Error!);
            }

            var reservation = order.RecordReservation(branchName, baseRef, now);
            if (!reservation.IsSuccess)
            {
                return Result<OrderDetail>.Fail(reservation.Error!);
            }

            if (newBench)
            {
                await write.Benches.UpdateAsync(bench, ct);
            }
            else
            {
                await write.Benches.UpdateAsync(bench, ct);
            }

            await write.Orders.UpdateAsync(order, ct);

            var recovery = JsonSerializer.Serialize(
                new BenchActivationRecovery(order.Number, bench.Number, branchName, baseRef, benchPath, newBench),
                KitchenJsonContext.Default.BenchActivationRecovery);

            operation = await journal.BeginAsync(
                write,
                new OperationStart(OperationKind.BenchActivation, order.Number, bench.Number, recovery),
                ct);

            await write.CommitAsync(ct);
        }

        await journal.AppendAsync(operation, $"# preparing bench {bench.Number:D2} at {benchPath}", ct);
        await journal.AppendAsync(operation, $"# branch {branchName} from {baseRef}", ct);
        fileSystem.CreateDirectory(pathLayout.BenchRoot(context.KitchenId, setup.BenchRoot));

        var isNewBenchDirectory = newBench || !fileSystem.DirectoryExists(benchPath);
        GitResult gitResult;
        if (isNewBenchDirectory)
        {
            gitResult = branchExists
                ? await worktrees.AddExistingAsync(benchPath, branchName)
                : await worktrees.AddNewAsync(benchPath, branchName, baseRef);
        }
        else
        {
            var current = worktreeList.FirstOrDefault(candidate =>
                string.Equals(fileSystem.CanonicalizePath(candidate.Path), fileSystem.CanonicalizePath(benchPath), StringComparison.Ordinal));
            gitResult = string.Equals(current?.Branch, branchName, StringComparison.Ordinal)
                ? new GitResult(0, string.Empty, string.Empty, "git worktree already on branch")
                : branchExists
                    ? await branches.CheckoutAsync(benchPath, branchName)
                    : await branches.CreateInWorktreeAsync(benchPath, branchName, baseRef);
        }

        if (!gitResult.Success)
        {
            await journal.AppendAsync(operation, gitResult.StandardError, ct);
            return await FailActivationAsync(
                order,
                bench,
                setup,
                operation,
                GitError(gitResult, $"Could not prepare bench {bench.Number:D2}.", "Resolve the git error and retry the start."));
        }

        await journal.AppendAsync(operation, $"# git: {gitResult.DisplayCommandLine}", ct);

        if (!string.IsNullOrWhiteSpace(setup.SetupScript))
        {
            await journal.AppendAsync(operation, "# running setup script", ct);
            var scriptResult = await shellRunner.RunAsync(
                setup.SetupScript,
                benchPath,
                BuildScriptEnvironment(order, bench, branchName, baseRef, newBench, setup),
                line => journal.AppendAsync(operation, line, ct),
                line => journal.AppendAsync(operation, line, ct),
                ct);

            if (scriptResult.ExitCode != 0)
            {
                await journal.AppendAsync(operation, $"# setup script exited with code {scriptResult.ExitCode}", ct);
                return await FailActivationAsync(
                    order,
                    bench,
                    setup,
                    operation,
                    new KitchenError(
                        KitchenErrorCode.OperationFailed,
                        $"The setup script failed with exit code {scriptResult.ExitCode}.",
                        string.IsNullOrWhiteSpace(scriptResult.StandardError) ? scriptResult.StandardOutput : scriptResult.StandardError,
                        "Fix the setup script or release the bench, then retry.",
                        operation.Id));
            }
        }

        await using (var ready = await unitOfWorkFactory.BeginAsync(false, ct))
        {
            var freshBenches = await ready.Benches.GetAsync(bench.Number, ct);
            if (freshBenches is null)
            {
                return await FailActivationAsync(
                    order,
                    bench,
                    setup,
                    operation,
                    new KitchenError(KitchenErrorCode.OperationFailed, "The bench reservation disappeared.", null, null, operation.Id));
            }

            var markReady = freshBenches.MarkReady(clock.UtcNow);
            if (!markReady.IsSuccess)
            {
                return await FailActivationAsync(
                    order,
                    freshBenches,
                    setup,
                    operation,
                    new KitchenError(KitchenErrorCode.OperationFailed, markReady.Error!.Message, null, null, operation.Id));
            }

            await ready.Benches.UpdateAsync(freshBenches, ct);
            await ready.CommitAsync(ct);
        }

        await using (var activate = await unitOfWorkFactory.BeginAsync(false, ct))
        {
            var freshOrder = await activate.Orders.GetAsync(order.Number, ct);
            var freshBench = await activate.Benches.GetAsync(bench.Number, ct);
            if (freshOrder is null || freshBench is null)
            {
                return await FailActivationAsync(
                    order,
                    bench,
                    setup,
                    operation,
                    new KitchenError(KitchenErrorCode.OperationFailed, "The order or bench disappeared during activation.", null, null, operation.Id));
            }

            var activated = freshOrder.Activate(clock.UtcNow);
            if (!activated.IsSuccess)
            {
                return await FailActivationAsync(
                    freshOrder,
                    freshBench,
                    setup,
                    operation,
                    new KitchenError(KitchenErrorCode.OperationFailed, activated.Error!.Message, null, null, operation.Id));
            }

            var occupied = freshBench.Occupy(clock.UtcNow);
            if (!occupied.IsSuccess)
            {
                return await FailActivationAsync(
                    freshOrder,
                    freshBench,
                    setup,
                    operation,
                    new KitchenError(KitchenErrorCode.OperationFailed, occupied.Error!.Message, null, null, operation.Id));
            }

            await activate.Orders.UpdateAsync(freshOrder, ct);
            await activate.Benches.UpdateAsync(freshBench, ct);
            await journal.SucceedAsync(activate, operation, ct);
            await activate.CommitAsync(ct);

            events.Publish(new OrderChanged(freshOrder.Number, OrderChange.Started, clock.UtcNow));
            events.Publish(new BenchChanged(freshBench.Number, BenchChange.Assigned, clock.UtcNow));
            return Result<OrderDetail>.Ok(OrderMapping.ToDetail(freshOrder, freshBench));
        }
    }

    private async Task<Result<OrderDetail>> FailActivationAsync(
        Order order,
        Bench bench,
        KitchenSetup setup,
        OperationHandle operation,
        KitchenError error)
    {
        var ct = CancellationToken.None;
        var errorWithOperation = error.OperationId is null ? error with { OperationId = operation.Id } : error;

        await using (var fail = await unitOfWorkFactory.BeginAsync(false, ct))
        {
            await journal.FailAsync(fail, operation, errorWithOperation, ct);
            await fail.CommitAsync(ct);
        }

        var safety = await safetyChecker.CheckActivationFailureAsync(bench, order, setup.BenchRoot, ct);

        await using (var release = await unitOfWorkFactory.BeginAsync(false, ct))
        {
            var freshBench = await release.Benches.GetAsync(bench.Number, ct);
            if (freshBench is not null)
            {
                if (safety.IsSafe)
                {
                    if (fileSystem.DirectoryExists(freshBench.Path))
                    {
                        var detached = await branches.DetachAsync(freshBench.Path);
                        await journal.AppendAsync(operation, $"# detach: {detached.DisplayCommandLine}", ct);
                    }

                    freshBench.Release(clock.UtcNow);
                }
                else
                {
                    freshBench.MarkHealth(safety.Health, safety.Diagnostic);
                }

                await release.Benches.UpdateAsync(freshBench, ct);
            }

            await release.CommitAsync(ct);

            if (freshBench is not null)
            {
                events.Publish(new BenchChanged(
                    freshBench.Number,
                    safety.IsSafe ? BenchChange.Released : BenchChange.HealthChanged,
                    clock.UtcNow));
            }
        }

        return Result<OrderDetail>.Fail(errorWithOperation);
    }

    private IReadOnlyDictionary<string, string> BuildScriptEnvironment(
        Order order,
        Bench bench,
        string branchName,
        string baseRef,
        bool newBench,
        KitchenSetup setup) =>
        new Dictionary<string, string>
        {
            ["CODEKITCHEN_KITCHEN_ID"] = context.KitchenId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["CODEKITCHEN_KITCHEN_ROOT"] = context.RepositoryRoot,
            ["CODEKITCHEN_BENCH_NUMBER"] = bench.Number.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["CODEKITCHEN_BENCH_PATH"] = bench.Path,
            ["CODEKITCHEN_ORDER_NUMBER"] = order.Number.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["CODEKITCHEN_BRANCH"] = branchName,
            ["CODEKITCHEN_BASE_REF"] = baseRef,
            ["CODEKITCHEN_NEW_BENCH"] = newBench ? "1" : "0"
        };

    private static KitchenError GitError(GitResult result, string message, string hint) =>
        new(
            KitchenErrorCode.OperationFailed,
            message,
            string.IsNullOrWhiteSpace(result.StandardError) ? result.StandardOutput : result.StandardError,
            hint,
            null);
}
