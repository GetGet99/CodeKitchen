using CodeKitchen.Application.Abstractions.Git;
using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Application.Domain.Benches;
using CodeKitchen.Application.Domain.Orders;
using CodeKitchen.Contracts.Benches;

namespace CodeKitchen.Application.UseCases.Benches;

public sealed record BenchHealthResult(BenchHealth Health, string? Diagnostic);

public sealed class BenchHealthProbe(IGitProbe probe, IFileSystem fileSystem)
{
    public async Task<BenchHealthResult> ProbeAsync(
        Bench bench,
        Order? order,
        IReadOnlyList<WorktreeInfo> worktrees,
        CancellationToken ct)
    {
        if (!fileSystem.DirectoryExists(bench.Path))
        {
            return new BenchHealthResult(BenchHealth.Missing, "The bench directory is missing on disk.");
        }

        var canonicalPath = fileSystem.CanonicalizePath(bench.Path);
        var worktree = worktrees.FirstOrDefault(candidate =>
            string.Equals(fileSystem.CanonicalizePath(candidate.Path), canonicalPath, StringComparison.Ordinal));

        if (worktree is null)
        {
            return new BenchHealthResult(BenchHealth.Broken, "The bench path is not a registered git worktree.");
        }

        if (order?.BranchName is { } orderBranch)
        {
            if (!string.Equals(worktree.Branch, orderBranch, StringComparison.Ordinal))
            {
                return new BenchHealthResult(
                    BenchHealth.Broken,
                    $"The bench has '{worktree.Branch ?? "detached HEAD"}' checked out instead of '{orderBranch}'.");
            }

            if (IsCheckedOutElsewhere(worktrees, orderBranch, canonicalPath))
            {
                return new BenchHealthResult(
                    BenchHealth.Broken,
                    $"Branch '{orderBranch}' is checked out in another worktree.");
            }
        }

        var status = await probe.GetWorktreeStatusAsync(bench.Path, ct);
        if (status.OperationInProgress is not null)
        {
            return new BenchHealthResult(BenchHealth.Broken, $"Git operation in progress: {status.OperationInProgress}.");
        }

        if (!status.IsClean)
        {
            return new BenchHealthResult(BenchHealth.Dirty, "The bench has uncommitted changes.");
        }

        return new BenchHealthResult(BenchHealth.Ok, null);
    }

    private bool IsCheckedOutElsewhere(
        IReadOnlyList<WorktreeInfo> worktrees,
        string branch,
        string canonicalAllowedPath) =>
        worktrees.Any(worktree =>
            string.Equals(worktree.Branch, branch, StringComparison.Ordinal) &&
            !string.Equals(fileSystem.CanonicalizePath(worktree.Path), canonicalAllowedPath, StringComparison.Ordinal));
}
