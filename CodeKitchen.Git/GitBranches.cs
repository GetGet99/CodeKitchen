using CodeKitchen.Application.Abstractions.Git;

namespace CodeKitchen.Git;

public sealed class GitBranches(GitProcess git) : IGitBranches
{
    public Task<GitResult> FetchAsync(string remote, string branch) =>
        git.RunAsync(["fetch", remote, branch]);

    public Task<GitResult> CreateInWorktreeAsync(string worktreePath, string branch, string baseRef) =>
        git.RunInDirectoryAsync(worktreePath, ["checkout", "--no-track", "-b", branch, baseRef]);

    public Task<GitResult> CheckoutAsync(string worktreePath, string branch) =>
        git.RunInDirectoryAsync(worktreePath, ["checkout", branch]);

    public Task<GitResult> DetachAsync(string worktreePath) =>
        git.RunInDirectoryAsync(worktreePath, ["checkout", "--detach", "HEAD"]);

    public Task<GitResult> DeleteAsync(string branch, bool force)
    {
        var args = new List<string> { "branch", "-d" };
        if (force)
        {
            args.Add("-f");
        }

        args.Add(branch);
        return git.RunAsync(args);
    }
}

public sealed class GitWorktrees(GitProcess git) : IGitWorktrees
{
    public Task<GitResult> AddNewAsync(string path, string branch, string baseRef) =>
        git.RunAsync(["worktree", "add", "--no-track", "-b", branch, path, baseRef]);

    public Task<GitResult> AddExistingAsync(string path, string branch) =>
        git.RunAsync(["worktree", "add", path, branch]);

    public Task<GitResult> RemoveAsync(string path, bool force)
    {
        var args = new List<string> { "worktree", "remove" };
        if (force)
        {
            args.Add("--force");
        }

        args.Add(path);
        return git.RunAsync(args);
    }

    public Task<GitResult> PruneAsync() => git.RunAsync(["worktree", "prune"]);

    public async Task<GitResult> DiscardChangesAsync(string path)
    {
        var reset = await git.RunInDirectoryAsync(path, ["reset", "--hard", "HEAD"]);
        if (!reset.Success)
        {
            return reset;
        }

        return await git.RunInDirectoryAsync(path, ["clean", "-fd"]);
    }
}
