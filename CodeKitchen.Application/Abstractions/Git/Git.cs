using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Git;
using CodeKitchen.Application.Abstractions.Persistence;

namespace CodeKitchen.Application.Abstractions.Git;

public sealed record GitResult(int ExitCode, string StandardOutput, string StandardError, string DisplayCommandLine)
{
    public bool Success => ExitCode == 0;

    public KitchenError ToError(KitchenErrorCode code, string message) =>
        new(code, message, string.IsNullOrWhiteSpace(StandardError) ? StandardOutput : StandardError, null, null);
}

public sealed record WorktreeInfo(string Path, string? Head, string? Branch, bool IsBare, bool IsDetached);

public sealed record WorktreeStatus(
    string? Branch,
    bool IsDetached,
    bool IsClean,
    string? OperationInProgress,
    string StatusOutput);

public interface IGitProbe
{
    Task<Result<RepositoryIdentity>> ResolveAsync(string folder, CancellationToken ct);

    Task<IReadOnlyList<WorktreeInfo>> ListWorktreesAsync(CancellationToken ct);

    Task<bool> LocalBranchExistsAsync(string branch, CancellationToken ct);

    Task<bool> RemoteTrackingRefExistsAsync(string remoteRef, CancellationToken ct);

    Task<IReadOnlyList<string>> ListRemotesAsync(CancellationToken ct);

    Task<IReadOnlyList<string>> ListLocalBranchesAsync(CancellationToken ct);

    Task<IReadOnlyList<RemoteRef>> ListRemoteTrackingBranchesAsync(CancellationToken ct);

    Task<string?> GetSuggestedDefaultRefAsync(CancellationToken ct);

    Task<string?> GetRevisionAsync(string revision, CancellationToken ct);

    Task<string?> GetWorktreeRevisionAsync(string worktreePath, string revision, CancellationToken ct);

    Task<WorktreeStatus> GetWorktreeStatusAsync(string path, CancellationToken ct);
}

public interface IGitBranches
{
    Task<GitResult> FetchAsync(string remote, string branch);

    Task<GitResult> CreateInWorktreeAsync(string worktreePath, string branch, string baseRef);

    Task<GitResult> CheckoutAsync(string worktreePath, string branch);

    Task<GitResult> DetachAsync(string worktreePath);

    Task<GitResult> DeleteAsync(string branch, bool force);
}

public interface IGitWorktrees
{
    Task<GitResult> AddNewAsync(string path, string branch, string baseRef);

    Task<GitResult> AddExistingAsync(string path, string branch);

    Task<GitResult> RemoveAsync(string path, bool force);

    Task<GitResult> PruneAsync();

    Task<GitResult> DiscardChangesAsync(string path);
}
