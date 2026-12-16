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
    BenchSafetyChecker safetyChecker,
    BenchHealthProbe healthProbe)
{
    public async Task ExecuteAsync(CancellationToken ct)
    {
        await using (var uow = await unitOfWorkFactory.BeginAsync(false, ct))
        {
            await uow.Operations.MarkRunningInterruptedAsync(clock.UtcNow, ct);
            await uow.CommitAsync(ct);
        }

        IReadOnlyList<Bench> benchRows;
        IReadOnlyList<Order> orders;
        string? setupRoot;

        await using (var read = await unitOfWorkFactory.BeginAsync(true, ct))
        {
            benchRows = await read.Benches.ListAsync(ct);
            orders = await read.Orders.ListAsync(ct);
            setupRoot = (await read.Kitchen.GetSetupAsync(ct))?.BenchRoot;
        }

        var orderByNumber = orders.ToDictionary(order => order.Number);
        var worktrees = await probe.ListWorktreesAsync(ct);
        var worktreeByPath = worktrees.ToDictionary(
            worktree => fileSystem.CanonicalizePath(worktree.Path),
            StringComparer.Ordinal);

        var healthByBench = new Dictionary<long, BenchHealthResult>();
        foreach (var bench in benchRows)
        {
            var order = bench.AssignedOrderNumber is null
                ? null
                : orderByNumber.GetValueOrDefault(bench.AssignedOrderNumber.Value);
            var health = await ReconcileBenchAsync(bench, order, worktrees, worktreeByPath, setupRoot, ct);
            if (health is not null)
            {
                healthByBench[bench.Number] = health;
            }
        }

        var benchByOrder = benchRows
            .Where(bench => bench.AssignedOrderNumber is not null)
            .ToDictionary(bench => bench.AssignedOrderNumber!.Value);

        foreach (var order in orders)
        {
            var health = benchByOrder.TryGetValue(order.Number, out var bench) &&
                         healthByBench.TryGetValue(bench.Number, out var probed)
                ? probed
                : null;
            var diagnostic = OrderDiagnostic(order, benchByOrder.GetValueOrDefault(order.Number), health, worktreeByPath);
            await UpdateOrderDiagnosticAsync(order, diagnostic, ct);
        }

        events.Publish(new KitchenReconciled(clock.UtcNow));
    }

    private async Task<BenchHealthResult?> ReconcileBenchAsync(
        Bench bench,
        Order? order,
        IReadOnlyList<WorktreeInfo> worktrees,
        IReadOnlyDictionary<string, WorktreeInfo> worktreeByPath,
        string? benchRootOverride,
        CancellationToken ct)
    {
        if (!fileSystem.DirectoryExists(bench.Path))
        {
            if (bench.AssignedOrderNumber is null)
            {
                await RemoveUnregisteredAsync(bench, ct);
                return null;
            }

            var missing = new BenchHealthResult(BenchHealth.Missing, "The bench directory is missing on disk.");
            await MarkHealthAsync(bench, missing.Health, missing.Diagnostic, ct);
            return missing;
        }

        var health = await healthProbe.ProbeAsync(bench, order, worktrees, ct);
        if (health.Health != BenchHealth.Ok)
        {
            await MarkHealthAsync(bench, health.Health, health.Diagnostic, ct);
            return health;
        }

        if (bench.Health != BenchHealth.Ok)
        {
            await MarkHealthAsync(bench, BenchHealth.Ok, null, ct);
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
                    return new BenchHealthResult(safety.Health, safety.Diagnostic);
                }
            }
            else
            {
                var broken = new BenchHealthResult(
                    BenchHealth.Broken,
                    $"Bench is {bench.State} for a planned order after an interrupted operation.");
                await MarkHealthAsync(bench, broken.Health, broken.Diagnostic, ct);
                return broken;
            }
        }

        return health;
    }

    private string? OrderDiagnostic(
        Order order,
        Bench? bench,
        BenchHealthResult? benchHealth,
        IReadOnlyDictionary<string, WorktreeInfo> worktreeByPath)
    {
        if (order.Status is not (OrderStatus.Active or OrderStatus.Paused))
        {
            return null;
        }

        if (bench is null)
        {
            return $"Order #{order.Number:D3} is {order.Status} but has no assigned bench.";
        }

        var canonicalPath = fileSystem.CanonicalizePath(bench.Path);
        if (!worktreeByPath.TryGetValue(canonicalPath, out var worktree))
        {
            return $"The bench for order #{order.Number:D3} is not a registered git worktree.";
        }

        if (order.BranchName is null)
        {
            return $"Order #{order.Number:D3} is {order.Status} but has no recorded branch.";
        }

        if (!string.Equals(worktree.Branch, order.BranchName, StringComparison.Ordinal))
        {
            return $"The bench for order #{order.Number:D3} has " +
                   $"'{worktree.Branch ?? "detached HEAD"}' checked out instead of '{order.BranchName}'.";
        }

        if (worktreeByPath.Values.Any(other =>
                string.Equals(other.Branch, order.BranchName, StringComparison.Ordinal) &&
                !string.Equals(fileSystem.CanonicalizePath(other.Path), canonicalPath, StringComparison.Ordinal)))
        {
            return $"Branch '{order.BranchName}' for order #{order.Number:D3} is checked out in another worktree.";
        }

        if (benchHealth is { Health: not BenchHealth.Ok })
        {
            return $"The bench for order #{order.Number:D3} is {benchHealth.Health}: {benchHealth.Diagnostic}";
        }

        return null;
    }

    private async Task UpdateOrderDiagnosticAsync(Order order, string? diagnostic, CancellationToken ct)
    {
        if (string.Equals(order.Diagnostic, diagnostic, StringComparison.Ordinal))
        {
            return;
        }

        await using var uow = await unitOfWorkFactory.BeginAsync(false, ct);
        var fresh = await uow.Orders.GetAsync(order.Number, ct);
        if (fresh is null)
        {
            return;
        }

        fresh.SetDiagnostic(diagnostic);
        await uow.Orders.UpdateAsync(fresh, ct);
        await uow.CommitAsync(ct);
    }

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

        if (fresh.Health == health && string.Equals(fresh.Diagnostic, diagnostic, StringComparison.Ordinal))
        {
            return;
        }

        fresh.MarkHealth(health, diagnostic);
        await uow.Benches.UpdateAsync(fresh, ct);
        await uow.CommitAsync(ct);
        events.Publish(new BenchChanged(fresh.Number, BenchChange.HealthChanged, clock.UtcNow));
    }
}
