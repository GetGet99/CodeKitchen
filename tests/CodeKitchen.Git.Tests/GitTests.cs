using CodeKitchen.Application.Abstractions.Git;
using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Git;
using CodeKitchen.Platform;
using Xunit;

namespace CodeKitchen.Git.Tests;

public class GitTestBase : IDisposable
{
    protected GitTestBase()
    {
        Root = Path.Combine(Path.GetTempPath(), "ck-git", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
        RepositoryPath = Path.Combine(Root, "repo");
        Directory.CreateDirectory(RepositoryPath);

        var processRunner = new ProcessRunner();
        Git = new GitProcess(processRunner) { DefaultWorkingDirectory = RepositoryPath };
        Probe = new GitProbe(Git, new FileSystem());
        Branches = new GitBranches(Git);
        Worktrees = new GitWorktrees(Git);
        s = new ShellRunner(processRunner);
    }

    protected string Root { get; }

    protected string RepositoryPath { get; }

    protected GitProcess Git { get; }

    protected IGitProbe Probe { get; }

    protected IGitBranches Branches { get; }

    protected IGitWorktrees Worktrees { get; }

    protected IShellRunner s { get; }

    protected async Task RunGitAsync(params string[] args)
    {
        var result = await Git.RunAsync(args, RepositoryPath);
        Assert.True(result.Success, $"git {string.Join(' ', args)} failed: {result.StandardError}");
    }

    protected async Task InitializeRepositoryAsync(string defaultBranch = "main")
    {
        await RunGitAsync("init", "-b", defaultBranch);
        await RunGitAsync("config", "user.email", "test@codekitchen.local");
        await RunGitAsync("config", "user.name", "CodeKitchen Test");
        await File.WriteAllTextAsync(Path.Combine(RepositoryPath, "README.md"), "hello\n");
        await RunGitAsync("add", ".");
        await RunGitAsync("commit", "-m", "initial");
    }

    protected async Task CommitFileAsync(string name, string content, string message)
    {
        await File.WriteAllTextAsync(Path.Combine(RepositoryPath, name), content);
        await RunGitAsync("add", name);
        await RunGitAsync("commit", "-m", message);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Root, recursive: true);
        }
        catch
        {
        }
    }
}

public class GitProbeTests : GitTestBase
{
    [Fact]
    public async Task Resolve_IdentifiesRepositoryIdentity()
    {
        await InitializeRepositoryAsync();
        var resolved = await Probe.ResolveAsync(RepositoryPath, CancellationToken.None);
        Assert.True(resolved.IsSuccess);
        Assert.Equal(Path.GetFullPath(RepositoryPath), resolved.Value!.RootPath);
        Assert.EndsWith(Path.Combine(".git"), resolved.Value.GitCommonDir);
    }

    [Fact]
    public async Task Resolve_FailsForPlainFolder()
    {
        var plain = Path.Combine(Root, "plain");
        Directory.CreateDirectory(plain);
        var resolved = await Probe.ResolveAsync(plain, CancellationToken.None);
        Assert.False(resolved.IsSuccess);
        Assert.Equal(Contracts.Common.KitchenErrorCode.NotAGitRepository, resolved.Error!.Code);
    }

    [Fact]
    public async Task Resolve_SubfolderMapsToSameToplevel()
    {
        await InitializeRepositoryAsync();
        Directory.CreateDirectory(Path.Combine(RepositoryPath, "src", "deep"));
        var resolved = await Probe.ResolveAsync(Path.Combine(RepositoryPath, "src", "deep"), CancellationToken.None);
        Assert.True(resolved.IsSuccess);
        Assert.Equal(Path.GetFullPath(RepositoryPath), resolved.Value!.RootPath);
    }

    [Fact]
    public async Task ListWorktrees_ParsesPorcelain()
    {
        await InitializeRepositoryAsync();
        var benchPath = Path.Combine(Root, "bench-001");
        var add = await Worktrees.AddNewAsync(benchPath, "codekitchen/001-task", "main");
        Assert.True(add.Success, add.StandardError);

        var worktrees = await Probe.ListWorktreesAsync(CancellationToken.None);
        Assert.Equal(2, worktrees.Count);
        var bench = worktrees.Single(worktree => worktree.Path == Path.GetFullPath(benchPath));
        Assert.Equal("codekitchen/001-task", bench.Branch);
        Assert.False(bench.IsDetached);
        Assert.NotNull(bench.Head);
    }

    [Fact]
    public async Task LocalBranchExists_DetectsBranches()
    {
        await InitializeRepositoryAsync();
        Assert.True(await Probe.LocalBranchExistsAsync("main", CancellationToken.None));
        Assert.False(await Probe.LocalBranchExistsAsync("nope", CancellationToken.None));
    }

    [Fact]
    public async Task ListRemoteTrackingBranches_IgnoresRemoteHead()
    {
        await InitializeRepositoryAsync();
        await RunGitAsync("update-ref", "refs/remotes/origin/main", "HEAD");
        await RunGitAsync("symbolic-ref", "refs/remotes/origin/HEAD", "refs/remotes/origin/main");

        var branches = await Probe.ListRemoteTrackingBranchesAsync(CancellationToken.None);

        Assert.Equal([new Contracts.Git.RemoteRef("origin", "main")], branches);
    }

    [Fact]
    public async Task GetWorktreeStatus_ReportsCleanAndDirtyStates()
    {
        await InitializeRepositoryAsync();
        var clean = await Probe.GetWorktreeStatusAsync(RepositoryPath, CancellationToken.None);
        Assert.True(clean.IsClean);
        Assert.Equal("main", clean.Branch);
        Assert.False(clean.IsDetached);

        await File.WriteAllTextAsync(Path.Combine(RepositoryPath, "untracked.txt"), "x");
        await File.AppendAllTextAsync(Path.Combine(RepositoryPath, "README.md"), "modified\n");
        var dirty = await Probe.GetWorktreeStatusAsync(RepositoryPath, CancellationToken.None);
        Assert.False(dirty.IsClean);

        await CommitFileAsync("untracked.txt", "x", "add untracked");
        await File.AppendAllTextAsync(Path.Combine(RepositoryPath, "README.md"), "again\n");
        var dirtyTracked = await Probe.GetWorktreeStatusAsync(RepositoryPath, CancellationToken.None);
        Assert.False(dirtyTracked.IsClean);
    }

    [Fact]
    public async Task GetWorktreeStatus_IgnoresIgnoredFiles()
    {
        await InitializeRepositoryAsync();
        await File.WriteAllTextAsync(Path.Combine(RepositoryPath, ".gitignore"), "cache/\n");
        await RunGitAsync("add", ".gitignore");
        await RunGitAsync("commit", "-m", "gitignore");
        Directory.CreateDirectory(Path.Combine(RepositoryPath, "cache"));
        await File.WriteAllTextAsync(Path.Combine(RepositoryPath, "cache", "npm"), "x");

        var status = await Probe.GetWorktreeStatusAsync(RepositoryPath, CancellationToken.None);
        Assert.True(status.IsClean);
    }

    [Fact]
    public async Task GetWorktreeStatus_DetectsRebaseInProgress()
    {
        await InitializeRepositoryAsync();
        await CommitFileAsync("a.txt", "1", "a");
        var benchPath = Path.Combine(Root, "bench-rebase");
        var add = await Worktrees.AddNewAsync(benchPath, "codekitchen/002-task", "main");
        Assert.True(add.Success, add.StandardError);

        await File.WriteAllTextAsync(Path.Combine(benchPath, "a.txt"), "2");
        await Git.RunInDirectoryAsync(benchPath, ["add", "a.txt"]);
        await Git.RunInDirectoryAsync(benchPath, ["commit", "-m", "change"]);

        // Simulate an in-progress rebase in the worktree's real git dir.
        var gitDirPointer = Path.Combine(benchPath, ".git");
        var gitDir = File.Exists(gitDirPointer)
            ? File.ReadAllText(gitDirPointer).Trim()["gitdir:".Length..].Trim()
            : gitDirPointer;
        Directory.CreateDirectory(gitDir);
        var sentinelBase = Path.Combine(gitDir, "rebase-merge");
        await File.WriteAllTextAsync(sentinelBase, "x");

        var status = await Probe.GetWorktreeStatusAsync(benchPath, CancellationToken.None);
        Assert.NotNull(status.OperationInProgress);
        File.Delete(sentinelBase);
    }

    [Fact]
    public async Task GetRevision_ResolvesCommit()
    {
        await InitializeRepositoryAsync();
        var revision = await Probe.GetRevisionAsync("main", CancellationToken.None);
        Assert.NotNull(revision);
        Assert.True(revision!.Length == 40);
        Assert.Null(await Probe.GetRevisionAsync("does-not-exist", CancellationToken.None));
    }

    [Fact]
    public async Task SuggestedDefaultRef_ReturnsNullWithoutOrigin()
    {
        await InitializeRepositoryAsync();
        Assert.Null(await Probe.GetSuggestedDefaultRefAsync(CancellationToken.None));
    }
}

public class GitMutationTests : GitTestBase
{
    [Fact]
    public async Task AddNewWorktree_CreatesBranchWithoutTracking()
    {
        await InitializeRepositoryAsync();
        var benchPath = Path.Combine(Root, "bench-001");
        var add = await Worktrees.AddNewAsync(benchPath, "codekitchen/001-task", "main");
        Assert.True(add.Success, add.StandardError);
        Assert.True(Directory.Exists(benchPath));

        await CommitFileAsync("work.md", "done", "work");

        var before = await Git.RunInDirectoryAsync(benchPath, ["branch", "-vv"]);
        Assert.Contains("codekitchen/001-task", before.StandardOutput);
        Assert.DoesNotContain("origin/", before.StandardOutput);
    }

    [Fact]
    public async Task CheckoutDetach_RoundTrips()
    {
        await InitializeRepositoryAsync();
        var benchPath = Path.Combine(Root, "bench-001");
        Assert.True((await Worktrees.AddNewAsync(benchPath, "codekitchen/001-task", "main")).Success);
        await RunGitAsync("branch", "feature-b", "main");

        var checkout = await Branches.CheckoutAsync(benchPath, "feature-b");
        Assert.True(checkout.Success, checkout.StandardError);
        var status = await Probe.GetWorktreeStatusAsync(benchPath, CancellationToken.None);
        Assert.Equal("feature-b", status.Branch);

        var detach = await Branches.DetachAsync(benchPath);
        Assert.True(detach.Success, detach.StandardError);
        var detached = await Probe.GetWorktreeStatusAsync(benchPath, CancellationToken.None);
        Assert.True(detached.IsDetached);
        Assert.Null(detached.Branch);
    }

    [Fact]
    public async Task RemovePrune_RemovesWorktree()
    {
        await InitializeRepositoryAsync();
        var benchPath = Path.Combine(Root, "bench-001");
        Assert.True((await Worktrees.AddNewAsync(benchPath, "codekitchen/001-task", "main")).Success);

        var removed = await Worktrees.RemoveAsync(benchPath, force: false);
        Assert.True(removed.Success, removed.StandardError);
        Assert.False(Directory.Exists(benchPath));

        await Worktrees.PruneAsync();
        var worktrees = await Probe.ListWorktreesAsync(CancellationToken.None);
        Assert.Single(worktrees);
    }

    [Fact]
    public async Task Remove_RefusesDirtyWorktreeWithoutForce()
    {
        await InitializeRepositoryAsync();
        var benchPath = Path.Combine(Root, "bench-001");
        Assert.True((await Worktrees.AddNewAsync(benchPath, "codekitchen/001-task", "main")).Success);
        await File.WriteAllTextAsync(Path.Combine(benchPath, "dirty.txt"), "x");

        var removed = await Worktrees.RemoveAsync(benchPath, force: false);
        Assert.False(removed.Success);
        Assert.True(Directory.Exists(benchPath));

        var forced = await Worktrees.RemoveAsync(benchPath, force: true);
        Assert.True(forced.Success, forced.StandardError);
        Assert.False(Directory.Exists(benchPath));
    }

    [Fact]
    public async Task Fetch_UnknownRemote_FailsWithStderr()
    {
        await InitializeRepositoryAsync();

        var fetch = await Branches.FetchAsync("missing", "main");

        Assert.False(fetch.Success);
        Assert.False(string.IsNullOrWhiteSpace(fetch.StandardError));
    }

    [Fact]
    public async Task DiscardChanges_ResetsWorkingTree()
    {
        await InitializeRepositoryAsync();
        var benchPath = Path.Combine(Root, "bench-001");
        Assert.True((await Worktrees.AddNewAsync(benchPath, "codekitchen/001-task", "main")).Success);

        await File.WriteAllTextAsync(Path.Combine(benchPath, "dirty.txt"), "x");
        await File.AppendAllTextAsync(Path.Combine(benchPath, "README.md"), "modified\n");
        var status = await Probe.GetWorktreeStatusAsync(benchPath, CancellationToken.None);
        Assert.False(status.IsClean);

        var discard = await Worktrees.DiscardChangesAsync(benchPath);
        Assert.True(discard.Success, discard.StandardError);

        var after = await Probe.GetWorktreeStatusAsync(benchPath, CancellationToken.None);
        Assert.True(after.IsClean, "reset --hard + clean -fd leaves a clean worktree");
    }
}
