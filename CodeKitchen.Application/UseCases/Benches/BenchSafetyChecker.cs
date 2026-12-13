using CodeKitchen.Application.Abstractions.Git;
using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Application.Domain.Benches;
using CodeKitchen.Application.Domain.Orders;
using CodeKitchen.Application.UseCases.Kitchens;
using CodeKitchen.Contracts.Benches;
using CodeKitchen.Contracts.Common;

namespace CodeKitchen.Application.UseCases.Benches;

public sealed record BenchSafety(bool IsSafe, BenchHealth Health, string? Diagnostic);

public sealed class BenchSafetyChecker(
    IGitProbe probe,
    IKitchenPathLayout pathLayout,
    IFileSystem fileSystem,
    KitchenContext context)
{
    public async Task<BenchSafety> CheckActivationFailureAsync(
        Bench bench,
        Order order,
        string? benchRootOverride,
        CancellationToken ct)
    {
        if (!fileSystem.DirectoryExists(bench.Path))
        {
            return new BenchSafety(true, BenchHealth.Missing, null);
        }

        var benchRoot = fileSystem.CanonicalizePath(pathLayout.BenchRoot(context.KitchenId, benchRootOverride));
        var benchPath = fileSystem.CanonicalizePath(bench.Path);
        if (!fileSystem.IsPathUnder(benchPath, benchRoot))
        {
            return new BenchSafety(false, BenchHealth.Broken, "The bench path is outside the kitchen bench root.");
        }

        var worktrees = await probe.ListWorktreesAsync(ct);
        var worktree = FindWorktree(worktrees, benchPath);
        if (worktree is null)
        {
            return new BenchSafety(false, BenchHealth.Broken, "The bench path is not a registered git worktree.");
        }

        if (order.BranchName is null)
        {
            return new BenchSafety(false, BenchHealth.Broken, "The order has no recorded branch.");
        }

        if (!string.Equals(worktree.Branch, order.BranchName, StringComparison.Ordinal))
        {
            return new BenchSafety(
                false,
                BenchHealth.Broken,
                $"The bench is on '{worktree.Branch ?? "detached HEAD"}' instead of '{order.BranchName}'.");
        }

        if (IsCheckedOutElsewhere(worktrees, order.BranchName, benchPath))
        {
            return new BenchSafety(false, BenchHealth.Broken, $"Branch '{order.BranchName}' is checked out in another worktree.");
        }

        var status = await probe.GetWorktreeStatusAsync(bench.Path, ct);
        if (status.OperationInProgress is not null)
        {
            return new BenchSafety(false, BenchHealth.Broken, $"The bench has a git operation in progress: {status.OperationInProgress}.");
        }

        if (!status.IsClean)
        {
            return new BenchSafety(false, BenchHealth.Dirty, "The setup attempt left uncommitted changes.");
        }

        var head = await probe.GetWorktreeRevisionAsync(bench.Path, "HEAD", ct);
        var baseRevision = await probe.GetRevisionAsync(order.BaseRef!, ct);
        if (head is null || baseRevision is null || !string.Equals(head, baseRevision, StringComparison.Ordinal))
        {
            return new BenchSafety(false, BenchHealth.Broken, "The setup script created commits on the order branch.");
        }

        return new BenchSafety(true, BenchHealth.Ok, null);
    }

    public Task<Result> CheckFinishAsync(Order order, Bench bench, CancellationToken ct) =>
        CheckWorktreeAsync(order, bench, requireClean: true, ct);

    public Task<Result> CheckDiscardAsync(Order order, Bench bench, CancellationToken ct) =>
        CheckWorktreeAsync(order, bench, requireClean: false, ct);

    private async Task<Result> CheckWorktreeAsync(Order order, Bench bench, bool requireClean, CancellationToken ct)
    {
        if (order.BranchName is null)
        {
            return Result.Fail(KitchenErrorCode.InvalidOrderState, $"Order #{order.Number:D3} has no branch.");
        }

        if (!fileSystem.DirectoryExists(bench.Path))
        {
            return Result.Fail(KitchenErrorCode.BenchMissing, $"Bench {bench.Number:D2} is missing on disk.", null, "Release bench ownership or recheck the bench.");
        }

        var benchPath = fileSystem.CanonicalizePath(bench.Path);
        var worktrees = await probe.ListWorktreesAsync(ct);
        var worktree = FindWorktree(worktrees, benchPath);
        if (worktree is null)
        {
            return Result.Fail(KitchenErrorCode.BenchMissing, $"Bench {bench.Number:D2} is not a registered git worktree.");
        }

        if (!string.Equals(worktree.Branch, order.BranchName, StringComparison.Ordinal))
        {
            return Result.Fail(
                KitchenErrorCode.WrongBranchCheckedOut,
                $"Bench {bench.Number:D2} has '{worktree.Branch ?? "detached HEAD"}' checked out instead of '{order.BranchName}'.");
        }

        if (IsCheckedOutElsewhere(worktrees, order.BranchName, benchPath))
        {
            return Result.Fail(
                KitchenErrorCode.BranchAlreadyCheckedOut,
                $"Branch '{order.BranchName}' is checked out in another worktree.");
        }

        var status = await probe.GetWorktreeStatusAsync(bench.Path, ct);
        if (status.OperationInProgress is not null)
        {
            return Result.Fail(
                KitchenErrorCode.GitOperationInProgress,
                $"Bench {bench.Number:D2} has a git operation in progress: {status.OperationInProgress}.");
        }

        if (!status.IsClean && requireClean)
        {
            return Result.Fail(
                KitchenErrorCode.BenchNotClean,
                $"Bench {bench.Number:D2} has uncommitted changes.",
                status.StatusOutput,
                "Commit or discard the changes before finishing the order.");
        }

        return Result.Ok();
    }

    public async Task<Result> CheckBranchNotCheckedOutElsewhereAsync(
        string branch,
        string? allowedBenchPath,
        CancellationToken ct)
    {
        var worktrees = await probe.ListWorktreesAsync(ct);
        var normalizedAllowed = allowedBenchPath is null ? null : fileSystem.CanonicalizePath(allowedBenchPath);
        if (IsCheckedOutElsewhere(worktrees, branch, normalizedAllowed))
        {
            return Result.Fail(
                KitchenErrorCode.BranchAlreadyCheckedOut,
                $"Branch '{branch}' is checked out in another worktree.");
        }

        return Result.Ok();
    }

    private WorktreeInfo? FindWorktree(IReadOnlyList<WorktreeInfo> worktrees, string canonicalPath) =>
        worktrees.FirstOrDefault(worktree =>
            string.Equals(fileSystem.CanonicalizePath(worktree.Path), canonicalPath, StringComparison.Ordinal));

    private bool IsCheckedOutElsewhere(
        IReadOnlyList<WorktreeInfo> worktrees,
        string branch,
        string? allowedBenchPath) =>
        worktrees.Any(worktree =>
            string.Equals(worktree.Branch, branch, StringComparison.Ordinal) &&
            !string.Equals(
                fileSystem.CanonicalizePath(worktree.Path),
                allowedBenchPath,
                StringComparison.Ordinal));
}
