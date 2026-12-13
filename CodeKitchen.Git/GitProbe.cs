using System.Globalization;
using CodeKitchen.Application.Abstractions.Git;
using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Git;

namespace CodeKitchen.Git;

public sealed class GitProbe(GitProcess git, IFileSystem fileSystem) : IGitProbe
{
    public async Task<Result<RepositoryIdentity>> ResolveAsync(string folder, CancellationToken ct)
    {
        var toplevel = await git.RunAsync(
            ["rev-parse", "--show-toplevel"],
            folder,
            ct: ct);

        if (!toplevel.Success)
        {
            return Result<RepositoryIdentity>.Fail(
                KitchenErrorCode.NotAGitRepository,
                $"'{folder}' is not inside a git repository.",
                toplevel.StandardError,
                "Choose a folder inside a git working tree.");
        }

        var isBare = await git.RunAsync(["rev-parse", "--is-bare-repository"], folder, ct: ct);
        if (isBare.Success && isBare.StandardOutput.Trim() == "true")
        {
            return Result<RepositoryIdentity>.Fail(
                KitchenErrorCode.NotAGitRepository,
                "Bare repositories are not supported.");
        }

        var commonDir = await git.RunAsync(["rev-parse", "--git-common-dir"], folder, ct: ct);
        if (!commonDir.Success)
        {
            return Result<RepositoryIdentity>.Fail(
                KitchenErrorCode.NotAGitRepository,
                "Could not resolve the git common directory.",
                commonDir.StandardError);
        }

        var rootPath = fileSystem.CanonicalizePath(toplevel.StandardOutput.Trim());
        var commonRaw = commonDir.StandardOutput.Trim();
        var commonPath = Path.IsPathRooted(commonRaw)
            ? commonRaw
            : Path.Combine(rootPath, commonRaw);
        commonPath = fileSystem.CanonicalizePath(commonPath);

        return Result<RepositoryIdentity>.Ok(new RepositoryIdentity(rootPath, commonPath));
    }

    public async Task<IReadOnlyList<WorktreeInfo>> ListWorktreesAsync(CancellationToken ct)
    {
        var result = await git.RunAsync(["worktree", "list", "--porcelain"], ct: ct);
        if (!result.Success)
        {
            return [];
        }

        var worktrees = new List<WorktreeInfo>();
        WorktreeInfo? current = null;

        foreach (var line in result.StandardOutput.Split('\n'))
        {
            if (line.Length == 0)
            {
                if (current is not null)
                {
                    worktrees.Add(current);
                    current = null;
                }

                continue;
            }

            if (line.StartsWith("worktree ", StringComparison.Ordinal))
            {
                current = new WorktreeInfo(
                    line["worktree ".Length..],
                    null,
                    null,
                    false,
                    false);
            }
            else if (current is not null && line.StartsWith("HEAD ", StringComparison.Ordinal))
            {
                current = current with { Head = line["HEAD ".Length..] };
            }
            else if (current is not null && line.StartsWith("branch ", StringComparison.Ordinal))
            {
                var branch = line["branch ".Length..];
                current = current with { Branch = branch.StartsWith("refs/heads/", StringComparison.Ordinal) ? branch["refs/heads/".Length..] : branch };
            }
            else if (current is not null && line.StartsWith("bare", StringComparison.Ordinal))
            {
                current = current with { IsBare = true };
            }
            else if (current is not null && line.StartsWith("detached", StringComparison.Ordinal))
            {
                current = current with { IsDetached = true };
            }
        }

        if (current is not null)
        {
            worktrees.Add(current);
        }

        return worktrees;
    }

    public Task<bool> LocalBranchExistsAsync(string branch, CancellationToken ct) =>
        ShowRefAsync($"refs/heads/{branch}", ct);

    public Task<bool> RemoteTrackingRefExistsAsync(string remoteRef, CancellationToken ct) =>
        ShowRefAsync($"refs/remotes/{remoteRef}", ct);

    public async Task<IReadOnlyList<string>> ListRemotesAsync(CancellationToken ct)
    {
        var result = await git.RunAsync(["remote"], ct: ct);
        if (!result.Success)
        {
            return [];
        }

        return result.StandardOutput
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .ToList();
    }

    public async Task<IReadOnlyList<string>> ListLocalBranchesAsync(CancellationToken ct)
    {
        var result = await git.RunAsync(["for-each-ref", "--format=%(refname:short)", "refs/heads"], ct: ct);
        if (!result.Success)
        {
            return [];
        }

        return result.StandardOutput
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .ToList();
    }

    public async Task<IReadOnlyList<RemoteRef>> ListRemoteTrackingBranchesAsync(CancellationToken ct)
    {
        var result = await git.RunAsync(["for-each-ref", "--format=%(refname:strip=2)", "refs/remotes"], ct: ct);
        if (!result.Success)
        {
            return [];
        }

        return result.StandardOutput
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .Where(line => line.IndexOf('/') > 0 && !line.EndsWith("/HEAD", StringComparison.Ordinal))
            .Select(line =>
            {
                var separator = line.IndexOf('/');
                return new RemoteRef(line[..separator], line[(separator + 1)..]);
            })
            .ToList();
    }

    public async Task<string?> GetSuggestedDefaultRefAsync(CancellationToken ct)
    {
        var result = await git.RunAsync(
            ["symbolic-ref", "--quiet", "--short", "refs/remotes/origin/HEAD"],
            ct: ct);
        return result.Success && !string.IsNullOrWhiteSpace(result.StandardOutput)
            ? result.StandardOutput.Trim()
            : null;
    }

    public async Task<string?> GetRevisionAsync(string revision, CancellationToken ct)
    {
        var result = await git.RunAsync(["rev-parse", "--verify", $"{revision}^{{commit}}"], ct: ct);
        return result.Success ? result.StandardOutput.Trim() : null;
    }

    public async Task<string?> GetWorktreeRevisionAsync(string worktreePath, string revision, CancellationToken ct)
    {
        var result = await git.RunAsync(["rev-parse", "--verify", $"{revision}^{{commit}}"], worktreePath, ct: ct);
        return result.Success ? result.StandardOutput.Trim() : null;
    }

    public async Task<WorktreeStatus> GetWorktreeStatusAsync(string path, CancellationToken ct)
    {
        if (!fileSystem.DirectoryExists(path))
        {
            return new WorktreeStatus(null, false, false, null, string.Empty);
        }

        var branch = await git.RunInDirectoryAsync(path, ["symbolic-ref", "--short", "-q", "HEAD"], ct: ct);
        var branchName = branch.Success && !string.IsNullOrWhiteSpace(branch.StandardOutput)
            ? branch.StandardOutput.Trim()
            : null;
        var detached = branchName is null;

        var operation = DetectInProgressOperation(path);

        var status = await git.RunInDirectoryAsync(
            path,
            ["status", "--porcelain", "--untracked-files=normal"],
            ct: ct);

        var clean = status.Success && status.StandardOutput.Length == 0;
        return new WorktreeStatus(branchName, detached, clean, operation, status.StandardOutput);
    }

    private async Task<bool> ShowRefAsync(string reference, CancellationToken ct)
    {
        var result = await git.RunAsync(["show-ref", "--verify", "--quiet", reference], ct: ct);
        return result.Success;
    }

    private static string? DetectInProgressOperation(string path)
    {
        var gitDir = ResolveGitDir(path);
        if (gitDir is null)
        {
            return null;
        }

        var sentinel = Path.Combine(gitDir, "rebase-merge");
        if (File.Exists(sentinel))
        {
            return "rebase/merge";
        }

        foreach (var name in new[] { "rebase-apply", "MERGE_HEAD", "CHERRY_PICK_HEAD", "REVERT_HEAD", "BISECT_LOG" })
        {
            if (File.Exists(Path.Combine(gitDir, name)))
            {
                return name switch
                {
                    "rebase-apply" => "rebase",
                    "MERGE_HEAD" => "merge",
                    "CHERRY_PICK_HEAD" => "cherry-pick",
                    "REVERT_HEAD" => "revert",
                    _ => "bisect"
                };
            }
        }

        return null;
    }

    private static string? ResolveGitDir(string path)
    {
        var gitDir = Path.Combine(path, ".git");
        if (Directory.Exists(gitDir))
        {
            return gitDir;
        }

        if (!File.Exists(gitDir))
        {
            return null;
        }

        var pointer = File.ReadAllText(gitDir).Trim();
        if (!pointer.StartsWith("gitdir:", StringComparison.Ordinal))
        {
            return null;
        }

        var target = pointer["gitdir:".Length..].Trim();
        return Directory.Exists(target) ? target : null;
    }
}
