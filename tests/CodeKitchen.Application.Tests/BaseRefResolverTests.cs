using CodeKitchen.Application.Abstractions.Git;
using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.UseCases.Git;
using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Git;
using Xunit;

namespace CodeKitchen.Application.Tests;

public class BaseRefResolverTests
{
    [Fact]
    public async Task RemoteRef_AlwaysFetchesEvenWhenTrackingRefExists()
    {
        var probe = new FakeProbe { RemoteTrackingRefExists = true };
        var branches = new FakeBranches();
        var resolver = new BaseRefResolver(probe, branches);

        var result = await resolver.ValidateAsync("origin/main", CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal(1, branches.FetchCalls);
        Assert.Equal(("origin", "main"), branches.LastFetch);
    }

    [Fact]
    public async Task RemoteRef_FetchFailureWithExistingTrackingRef_Succeeds()
    {
        var probe = new FakeProbe { RemoteTrackingRefExists = true };
        var branches = new FakeBranches
        {
            FetchResult = new GitResult(1, string.Empty, "offline", "git fetch origin main")
        };
        var resolver = new BaseRefResolver(probe, branches);

        var result = await resolver.ValidateAsync("origin/main", CancellationToken.None);

        Assert.True(result.IsSuccess, result.Error?.Message);
        Assert.Equal("origin/main", result.Value);
    }

    [Fact]
    public async Task RemoteRef_FetchFailureWithoutTrackingRef_FailsWithDetail()
    {
        var probe = new FakeProbe { RemoteTrackingRefExists = false };
        var branches = new FakeBranches
        {
            FetchResult = new GitResult(1, string.Empty, "offline", "git fetch origin main")
        };
        var resolver = new BaseRefResolver(probe, branches);

        var result = await resolver.ValidateAsync("origin/main", CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(KitchenErrorCode.BaseRefNotFound, result.Error!.Code);
        Assert.Equal("offline", result.Error.Detail);
    }

    [Fact]
    public async Task RemoteRef_FetchSucceedsWithoutTrackingRef_Fails()
    {
        var probe = new FakeProbe { RemoteTrackingRefExists = false };
        var branches = new FakeBranches();
        var resolver = new BaseRefResolver(probe, branches);

        var result = await resolver.ValidateAsync("origin/main", CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(KitchenErrorCode.BaseRefNotFound, result.Error!.Code);
    }

    private sealed class FakeProbe : IGitProbe
    {
        public bool RemoteTrackingRefExists { get; init; }

        public Task<IReadOnlyList<string>> ListRemotesAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<string>>(["origin"]);

        public Task<bool> RemoteTrackingRefExistsAsync(string remoteRef, CancellationToken ct) =>
            Task.FromResult(RemoteTrackingRefExists);

        public Task<bool> LocalBranchExistsAsync(string branch, CancellationToken ct) =>
            Task.FromResult(false);

        public Task<Result<RepositoryIdentity>> ResolveAsync(string folder, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<WorktreeInfo>> ListWorktreesAsync(CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<string>> ListLocalBranchesAsync(CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<RemoteRef>> ListRemoteTrackingBranchesAsync(CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<string?> GetSuggestedDefaultRefAsync(CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<string?> GetRevisionAsync(string revision, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<string?> GetWorktreeRevisionAsync(string worktreePath, string revision, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<WorktreeStatus> GetWorktreeStatusAsync(string path, CancellationToken ct) =>
            throw new NotSupportedException();
    }

    private sealed class FakeBranches : IGitBranches
    {
        public GitResult FetchResult { get; init; } = new(0, string.Empty, string.Empty, "git fetch origin main");

        public int FetchCalls { get; private set; }

        public (string Remote, string Branch) LastFetch { get; private set; }

        public Task<GitResult> FetchAsync(string remote, string branch)
        {
            FetchCalls++;
            LastFetch = (remote, branch);
            return Task.FromResult(FetchResult);
        }

        public Task<GitResult> CreateInWorktreeAsync(string worktreePath, string branch, string baseRef) =>
            throw new NotSupportedException();

        public Task<GitResult> CheckoutAsync(string worktreePath, string branch) =>
            throw new NotSupportedException();

        public Task<GitResult> DetachAsync(string worktreePath) =>
            throw new NotSupportedException();

        public Task<GitResult> DeleteAsync(string branch, bool force) =>
            throw new NotSupportedException();
    }
}
