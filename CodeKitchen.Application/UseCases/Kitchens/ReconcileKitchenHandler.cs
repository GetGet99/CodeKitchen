using CodeKitchen.Application.Abstractions.Events;
using CodeKitchen.Application.Abstractions.Git;
using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Application.Domain.Benches;
using CodeKitchen.Application.Domain.Operations;
using CodeKitchen.Application.Domain.Orders;
using CodeKitchen.Application.UseCases.Benches;
using CodeKitchen.Contracts.Benches;
using CodeKitchen.Contracts.Events;
using CodeKitchen.Contracts.Orders;

namespace CodeKitchen.Application.UseCases.Kitchens;

public sealed class ReconcileKitchenHandler(
    IUnitOfWorkFactory unitOfWorkFactory,
    IGitProbe probe,
    IFileSystem fileSystem,
    IClock clock,
    IKitchenEventPublisher events,
    BenchSafetyChecker safetyChecker)
{
    public async Task ExecuteAsync(CancellationToken ct)
    {
        await using (var uow = await unitOfWorkFactory.BeginAsync(false, ct))
        {
            await uow.Operations.MarkRunningInterruptedAsync(clock.UtcNow, ct);
            await uow.CommitAsync(ct);
        }

        IReadOnlyList<Bench> benchRows;
        Dictionary<long, Order> orderByNumber;
        string? setupRoot;

        await using (var read = await unitOfWorkFactory.BeginAsync(true, ct))
        {
            benchRows = await read.Benches.ListAsync(ct);
            orderByNumber = (await read.Orders.ListAsync(ct)).ToDictionary(order => order.Number);
            setupRoot = (await read.Kitchen.GetSetupAsync(ct))?.BenchRoot;
        }

        var worktrees = await probe.ListWorktreesAsync(ct);
        var worktreeByPath = worktrees.ToDictionary(
            worktree => fileSystem.CanonicalizePath(worktree.Path),
            StringComparer.Ordinal);

        foreach (var bench in benchRows)
        {
            await ReconcileBenchAsync(bench, orderByNumber, worktreeByPath, setupRoot, ct);
        }

        events.Publish(new KitchenReconciled(clock.UtcNow));
    }

    private async Task ReconcileBenchAsync(
        Bench bench,
        IReadOnlyDictionary<long, Order> orderByNumber,
        IReadOnlyDictionary<string, WorktreeInfo> worktreeByPath,
        string? benchRootOverride,
        CancellationToken ct)
    {
        var canonicalPath = fileSystem.CanonicalizePath(bench.Path);
        if (!fileSystem.DirectoryExists(bench.Path))
        {
            if (bench.AssignedOrderNumber is null)
            {
                await RemoveUnregisteredAsync(bench, ct);
            }
            else
            {
                await MarkHealthAsync(bench, BenchHealth.Missing, "The bench directory is missing on disk.", ct);
            }

            return;
        }

        if (!worktreeByPath.TryGetValue(canonicalPath, out var worktree))
        {
            await MarkHealthAsync(bench, BenchHealth.Broken, "The bench path is not a registered git worktree.", ct);
            return;
        }

        var order = bench.AssignedOrderNumber is not null
            ? orderByNumber.GetValueOrDefault(bench.AssignedOrderNumber.Value)
            : null;

        if (order is not null && order.BranchName is not null)
        {
            if (!string.Equals(worktree.Branch, order.BranchName, StringComparison.Ordinal))
            {
                await MarkHealthAsync(
                    bench,
                    BenchHealth.Broken,
                    $"The bench has '{worktree.Branch ?? "detached HEAD"}' checked out instead of '{order.BranchName}'.",
                    ct);
                return;
            }

            if (worktreesCheckoutElsewhere(worktreeByPath, order.BranchName, canonicalPath))
            {
                await MarkHealthAsync(
                    bench,
                    BenchHealth.Broken,
                    $"Branch '{order.BranchName}' is checked out in another worktree.",
                    ct);
                return;
            }
        }

        var status = await probe.GetWorktreeStatusAsync(bench.Path, ct);
        if (status.OperationInProgress is not null)
        {
            await MarkHealthAsync(
                bench,
                BenchHealth.Broken,
                $"Git operation in progress: {status.OperationInProgress}.",
                ct);
            return;
        }

        if (!status.IsClean)
        {
            await MarkHealthAsync(bench, BenchHealth.Dirty, "The bench has uncommitted changes.", ct);
            return;
        }

        if (bench.AssignedOrderNumber is not null && order is not null && order.Status is OrderStatus.Planned)
        {
            if (bench.State is BenchState.Preparing or BenchState.Ready)
            {
                var safety = await safetyChecker.CheckActivationFailureAsync(bench, order, benchRootOverride, ct);
                if (safety.IsSafe)
                {
                    await using var uow = await unitOfWorkFactory.BeginAsync(false, ct);
                    var fresh = await uow.Benches.GetAsync(bench.Number, ct);
                    if (fresh is not null)
                    {
                        fresh.Release(clock.UtcNow);
                        await uow.Benches.UpdateAsync(fresh, ct);
                        await uow.CommitAsync(ct);
                    }
                }
                else
                {
                    await MarkHealthAsync(bench, safety.Health, safety.Diagnostic, ct);
                }
            }
            else
            {
                await MarkHealthAsync(
                    bench,
                    BenchHealth.Broken,
                    $"Bench is {bench.State} for a planned order after an interrupted operation.",
                    ct);
            }
        }
    }

    private bool worktreesCheckoutElsewhere(
        IReadOnlyDictionary<string, WorktreeInfo> worktreeByPath,
        string branch,
        string allowedPath) =>
        worktreeByPath.Values.Any(worktree =>
            string.Equals(worktree.Branch, branch, StringComparison.Ordinal) &&
            !string.Equals(fileSystem.CanonicalizePath(worktree.Path), allowedPath, StringComparison.Ordinal));

    private async Task RemoveUnregisteredAsync(Bench bench, CancellationToken ct)
    {
        await using var uow = await unitOfWorkFactory.BeginAsync(false, ct);
        await uow.Benches.DeleteAsync(bench.Number, ct);
        await uow.CommitAsync(ct);
        events.Publish(new BenchChanged(bench.Number, BenchChange.Removed, clock.UtcNow));
    }

    private async Task MarkHealthAsync(Bench bench, BenchHealth health, string? diagnostic, CancellationToken ct)
    {
        await using var uow = await unitOfWorkFactory.BeginAsync(false, ct);
        var fresh = await uow.Benches.GetAsync(bench.Number, ct);
        if (fresh is null)
        {
            return;
        }

        fresh.MarkHealth(health, diagnostic);
        await uow.Benches.UpdateAsync(fresh, ct);
        await uow.CommitAsync(ct);
        events.Publish(new BenchChanged(fresh.Number, BenchChange.HealthChanged, clock.UtcNow));
    }
}
