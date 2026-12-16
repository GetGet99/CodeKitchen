using CodeKitchen.Application.Abstractions.Events;
using CodeKitchen.Application.Abstractions.Git;
using CodeKitchen.Application.Abstractions.Operations;
using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Application.Domain.Benches;
using CodeKitchen.Application.Domain.Kitchens;
using CodeKitchen.Application.Domain.Operations;
using CodeKitchen.Application.Mapping;
using CodeKitchen.Application.UseCases.Kitchens;
using CodeKitchen.Contracts.Benches;
using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Events;
using CodeKitchen.Contracts.Orders;

namespace CodeKitchen.Application.UseCases.Benches;

public sealed class RemoveBenchHandler(
    IUnitOfWorkFactory unitOfWorkFactory,
    IGitWorktrees worktrees,
    IGitProbe probe,
    IOperationJournal journal,
    IKitchenEventPublisher events,
    IClock clock,
    IFileSystem fileSystem,
    IKitchenPathLayout pathLayout,
    IGitMutationGate mutationGate,
    KitchenContext context)
{
    public async Task<Result> ExecuteAsync(BenchRemovalRequest request)
    {
        using var gate = await mutationGate.EnterAsync(CancellationToken.None);
        var ct = CancellationToken.None;

        KitchenSetup setup;
        Bench? bench;
        await using (var read = await unitOfWorkFactory.BeginAsync(true, ct))
        {
            var loadedSetup = await read.Kitchen.GetSetupAsync(ct);
            if (loadedSetup is null)
            {
                return Result.Fail(KitchenErrorCode.SetupRequired, "Finish kitchen setup first.");
            }

            setup = loadedSetup;
            bench = await read.Benches.GetAsync(request.BenchNumber, ct);
            if (bench is null)
            {
                return Result.Fail(KitchenErrorCode.BenchMissing, $"Bench {request.BenchNumber:D2} does not exist.");
            }
        }

        var benchPath = bench.Path;
        if (bench.AssignedOrderNumber is not null)
        {
            return Result.Fail(
                KitchenErrorCode.BenchBusy,
                $"Bench {bench.Number:D2} is assigned to order #{bench.AssignedOrderNumber.Value:D3}.",
                null,
                "Serve or abandon the order before removing the bench.");
        }

        var benchRoot = fileSystem.CanonicalizePath(pathLayout.BenchRoot(context.KitchenId, setup.BenchRoot));
        var canonicalBenchPath = fileSystem.CanonicalizePath(benchPath);
        if (!fileSystem.IsPathUnder(canonicalBenchPath, benchRoot))
        {
            return Result.Fail(
                KitchenErrorCode.BenchMissing,
                $"Bench {bench.Number:D2} path is outside the bench root.",
                null,
                "Release ownership instead of deleting an unowned directory.");
        }

        OperationHandle operation;
        await using (var start = await unitOfWorkFactory.BeginAsync(false, ct))
        {
            operation = await journal.BeginAsync(
                start,
                new OperationStart(OperationKind.BenchRemoval, null, bench.Number, null),
                ct);
            await start.CommitAsync(ct);
        }

        if (fileSystem.DirectoryExists(benchPath))
        {
            var registeredWorktrees = await probe.ListWorktreesAsync(ct);
            var registered = registeredWorktrees.Any(worktree =>
                string.Equals(fileSystem.CanonicalizePath(worktree.Path), canonicalBenchPath, StringComparison.Ordinal));

            if (!registered)
            {
                return await FailAsync(
                    operation,
                    new KitchenError(
                        KitchenErrorCode.BenchMissing,
                        $"Bench {bench.Number:D2} is not a registered worktree; refusing to delete the directory.",
                        null,
                        "Release ownership instead.",
                        operation.Id));
            }

            var removed = await worktrees.RemoveAsync(benchPath, request.Force);
            await journal.AppendAsync(operation, $"# git: {removed.DisplayCommandLine}", ct);
            if (!removed.Success)
            {
                await journal.AppendAsync(
                    operation,
                    string.IsNullOrWhiteSpace(removed.StandardError) ? removed.StandardOutput : removed.StandardError,
                    ct);
                return await FailAsync(
                    operation,
                    new KitchenError(
                        KitchenErrorCode.OperationFailed,
                        $"Could not remove bench {bench.Number:D2}.",
                        string.IsNullOrWhiteSpace(removed.StandardError) ? removed.StandardOutput : removed.StandardError,
                        request.Force
                            ? "Resolve the git error, then retry."
                            : "Commit or discard the bench changes first, or use force removal.",
                        operation.Id));
            }
        }
        else
        {
            await journal.AppendAsync(operation, "# bench directory already absent; removing registration only", ct);
        }

        await worktrees.PruneAsync();

        await using (var finish = await unitOfWorkFactory.BeginAsync(false, ct))
        {
            await finish.Benches.DeleteAsync(bench.Number, ct);
            await journal.SucceedAsync(finish, operation, ct);
            await finish.CommitAsync(ct);
        }

        events.Publish(new BenchChanged(bench.Number, BenchChange.Removed, clock.UtcNow));
        return Result.Ok();
    }

    private async Task<Result> FailAsync(OperationHandle operation, KitchenError error)
    {
        await using var fail = await unitOfWorkFactory.BeginAsync(false, CancellationToken.None);
        await journal.FailAsync(fail, operation, error, CancellationToken.None);
        await fail.CommitAsync(CancellationToken.None);
        return Result.Fail(error);
    }
}
