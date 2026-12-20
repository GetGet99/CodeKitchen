using CodeKitchen.Contracts.Api;
using CodeKitchen.Contracts.Benches;
using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Kitchens;
using CodeKitchen.Contracts.Orders;
using CodeKitchen.Storage.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CodeKitchen.Hosting.Tests;

[Collection("Hosting")]
public class BenchRootConformanceTests : HostingTestBase
{
    [Fact]
    public async Task CustomBenchRoot_RemoveAndRemoveUnusedSucceed()
    {
        var session = await OpenAndSetupAsync();
        var customRoot = Path.Combine(Home, "custom-benches");
        var saved = await session.Setup.SaveSetupAsync(
            new SaveKitchenSetupRequest("main", "", 15, 20, customRoot),
            CancellationToken.None);
        Assert.True(saved.IsSuccess, saved.Error?.Message);

        var first = await CreateAndStartAsync(session, "Custom root");
        Assert.StartsWith(Path.Combine(customRoot, "1"), first.Bench!.Path);
        Assert.True((await session.Orders.FinishAsync(
            new FinishOrderRequest(first.Number, FinishDisposition.Served))).IsSuccess);

        var removed = await session.Benches.RemoveAsync(new BenchRemovalRequest(first.Bench.Number, false));
        Assert.True(removed.IsSuccess, removed.Error?.Message);
        Assert.False(Directory.Exists(first.Bench.Path));

        var second = await CreateAndStartAsync(session, "Bulk removal");
        Assert.True((await session.Orders.FinishAsync(
            new FinishOrderRequest(second.Number, FinishDisposition.Served))).IsSuccess);
        var report = await session.Benches.RemoveUnusedAsync();
        Assert.True(report.IsSuccess, report.Error?.Message);
        Assert.True(Assert.Single(report.Value!.Results).Removed);
        Assert.False(Directory.Exists(second.Bench!.Path));
    }
}

[Collection("Hosting")]
public class RecheckConformanceTests : HostingTestBase
{
    [Fact]
    public async Task Recheck_OccupiedDirtyBench_ReportsDirty()
    {
        var session = await OpenAndSetupAsync();
        var detail = await CreateAndStartAsync(session, "Dirty occupied");
        await File.WriteAllTextAsync(Path.Combine(detail.Bench!.Path, "dirty.txt"), "uncommitted");

        var recheck = await session.Benches.RecheckAsync(detail.Bench.Number, CancellationToken.None);

        Assert.True(recheck.IsSuccess, recheck.Error?.Message);
        Assert.Equal(BenchHealth.Dirty, recheck.Value!.Health);
    }

    [Fact]
    public async Task Recheck_OccupiedWrongBranch_ReportsBroken()
    {
        var session = await OpenAndSetupAsync();
        var detail = await CreateAndStartAsync(session, "Wrong branch");
        var checkout = await Git.RunAsync(["checkout", "-b", "other"], detail.Bench!.Path);
        Assert.True(checkout.Success, checkout.StandardError);

        var recheck = await session.Benches.RecheckAsync(detail.Bench.Number, CancellationToken.None);

        Assert.True(recheck.IsSuccess, recheck.Error?.Message);
        Assert.Equal(BenchHealth.Broken, recheck.Value!.Health);
        Assert.Contains("instead of", recheck.Value.Diagnostic);
    }

    [Fact]
    public async Task Recheck_OccupiedBenchWithRebaseInProgress_ReportsBroken()
    {
        var session = await OpenAndSetupAsync();
        var detail = await CreateAndStartAsync(session, "Rebase in progress");
        var worktreeGitDir = File.ReadAllText(Path.Combine(detail.Bench!.Path, ".git"))
            .Trim()["gitdir:".Length..]
            .Trim();
        await File.WriteAllTextAsync(Path.Combine(worktreeGitDir, "rebase-apply"), string.Empty);

        var recheck = await session.Benches.RecheckAsync(detail.Bench.Number, CancellationToken.None);

        Assert.True(recheck.IsSuccess, recheck.Error?.Message);
        Assert.Equal(BenchHealth.Broken, recheck.Value!.Health);
        Assert.Contains("rebase", recheck.Value.Diagnostic);
    }
}

[Collection("Hosting")]
public class BenchRemovalConformanceTests : HostingTestBase
{
    [Fact]
    public async Task ForceRemoval_DirtyAvailableBench_RequiresAndHonorsForce()
    {
        var session = await OpenAndSetupAsync();
        var detail = await CreateAndStartAsync(session, "Force removal");
        Assert.True((await session.Orders.FinishAsync(
            new FinishOrderRequest(detail.Number, FinishDisposition.Served))).IsSuccess);
        await File.WriteAllTextAsync(Path.Combine(detail.Bench!.Path, "dirty.txt"), "uncommitted");

        var normal = await session.Benches.RemoveAsync(new BenchRemovalRequest(detail.Bench.Number, false));
        Assert.False(normal.IsSuccess);
        Assert.True(Directory.Exists(detail.Bench.Path));

        var forced = await session.Benches.RemoveAsync(new BenchRemovalRequest(detail.Bench.Number, true));
        Assert.True(forced.IsSuccess, forced.Error?.Message);
        Assert.False(Directory.Exists(detail.Bench.Path));
        Assert.Empty((await session.Benches.GetAsync(CancellationToken.None)).Value!.Benches);
    }

    [Fact]
    public async Task ForceRemoval_GitFailure_LeavesDirectoryAndRow()
    {
        var session = await OpenAndSetupAsync();
        var detail = await CreateAndStartAsync(session, "Locked removal");
        Assert.True((await session.Orders.FinishAsync(
            new FinishOrderRequest(detail.Number, FinishDisposition.Served))).IsSuccess);

        var locked = await Git.RunAsync(["worktree", "lock", detail.Bench!.Path], Root);
        Assert.True(locked.Success, locked.StandardError);

        var removed = await session.Benches.RemoveAsync(new BenchRemovalRequest(detail.Bench.Number, true));

        Assert.False(removed.IsSuccess);
        Assert.True(Directory.Exists(detail.Bench.Path));
        Assert.Single((await session.Benches.GetAsync(CancellationToken.None)).Value!.Benches);
    }

    [Fact]
    public async Task ForceRemoval_OccupiedBench_IsRefused()
    {
        var session = await OpenAndSetupAsync();
        var detail = await CreateAndStartAsync(session, "Occupied removal");

        var removed = await session.Benches.RemoveAsync(new BenchRemovalRequest(detail.Bench!.Number, true));

        Assert.False(removed.IsSuccess);
        Assert.Equal(KitchenErrorCode.BenchBusy, removed.Error!.Code);
        Assert.True(Directory.Exists(detail.Bench.Path));
    }

    [Fact]
    public async Task ForceRemoval_OutsideConfiguredRoot_IsRefused()
    {
        var session = await OpenAndSetupAsync();
        var detail = await CreateAndStartAsync(session, "Outside root");
        Assert.True((await session.Orders.FinishAsync(
            new FinishOrderRequest(detail.Number, FinishDisposition.Served))).IsSuccess);

        var outside = Path.Combine(Home, "outside-bench");
        Directory.CreateDirectory(outside);
        await SetBenchPathAsync(detail.Bench!.Number, outside);

        var removed = await session.Benches.RemoveAsync(new BenchRemovalRequest(detail.Bench.Number, true));

        Assert.False(removed.IsSuccess);
        Assert.Equal(KitchenErrorCode.BenchMissing, removed.Error!.Code);
        Assert.True(Directory.Exists(outside));
    }

    [Fact]
    public async Task ForceRemoval_UnregisteredPath_IsRefused()
    {
        var session = await OpenAndSetupAsync();
        var detail = await CreateAndStartAsync(session, "Unregistered path");
        Assert.True((await session.Orders.FinishAsync(
            new FinishOrderRequest(detail.Number, FinishDisposition.Served))).IsSuccess);

        var unregistered = Path.Combine(PathLayout.DefaultBenchRoot(1), "bench-999");
        Directory.CreateDirectory(unregistered);
        await SetBenchPathAsync(detail.Bench!.Number, unregistered);

        var removed = await session.Benches.RemoveAsync(new BenchRemovalRequest(detail.Bench.Number, true));

        Assert.False(removed.IsSuccess);
        Assert.Equal(KitchenErrorCode.BenchMissing, removed.Error!.Code);
        Assert.True(Directory.Exists(unregistered));
    }

    private Task SetBenchPathAsync(long benchNumber, string path)
    {
        using var connection = SqliteConnectionFactory.Open(PathLayout.KitchenDatabasePath(1));
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE benches SET path = $path WHERE id = $id;";
        command.Parameters.AddWithValue("$path", path);
        command.Parameters.AddWithValue("$id", benchNumber);
        command.ExecuteNonQuery();
        return Task.CompletedTask;
    }
}

[Collection("Hosting")]
public class ReconciliationConformanceTests : HostingTestBase
{
    [Fact]
    public async Task ActiveOrderWithoutBench_GetsOrderDiagnostic()
    {
        var session = await OpenAndSetupAsync();
        var detail = await CreateAndStartAsync(session, "Orphaned order");
        await ExecuteSqlAsync("DELETE FROM benches WHERE assigned_order_id = $id;", detail.Number);

        var trigger = await session.Orders.CreateAsync(new CreateOrderRequest("Trigger"), CancellationToken.None);
        Assert.True(trigger.IsSuccess, trigger.Error?.Message);

        var reloaded = await session.Orders.GetAsync(detail.Number, CancellationToken.None);

        Assert.True(reloaded.IsSuccess, reloaded.Error?.Message);
        Assert.Contains("no assigned bench", reloaded.Value!.Diagnostic);
    }

    [Fact]
    public async Task ActiveOrderWithDetachedBench_GetsOrderDiagnostic()
    {
        var session = await OpenAndSetupAsync();
        var detail = await CreateAndStartAsync(session, "Detached order");
        var detach = await Git.RunAsync(["checkout", "--detach"], detail.Bench!.Path);
        Assert.True(detach.Success, detach.StandardError);

        var trigger = await session.Orders.CreateAsync(new CreateOrderRequest("Trigger"), CancellationToken.None);
        Assert.True(trigger.IsSuccess, trigger.Error?.Message);

        var reloaded = await session.Orders.GetAsync(detail.Number, CancellationToken.None);

        Assert.True(reloaded.IsSuccess, reloaded.Error?.Message);
        Assert.Contains("detached HEAD", reloaded.Value!.Diagnostic);
    }

    [Fact]
    public async Task ActiveOrderWithWrongBenchBranch_GetsOrderDiagnostic()
    {
        var session = await OpenAndSetupAsync();
        var detail = await CreateAndStartAsync(session, "Wrong branch order");
        var checkout = await Git.RunAsync(["checkout", "-b", "other"], detail.Bench!.Path);
        Assert.True(checkout.Success, checkout.StandardError);

        var trigger = await session.Orders.CreateAsync(new CreateOrderRequest("Trigger"), CancellationToken.None);
        Assert.True(trigger.IsSuccess, trigger.Error?.Message);

        var reloaded = await session.Orders.GetAsync(detail.Number, CancellationToken.None);

        Assert.True(reloaded.IsSuccess, reloaded.Error?.Message);
        Assert.Contains("checked out instead of", reloaded.Value!.Diagnostic);
    }

    [Fact]
    public async Task MutationAfterOutOfBandDirty_ReconcilesBenchHealth()
    {
        var session = await OpenAndSetupAsync();
        var detail = await CreateAndStartAsync(session, "Reconciled dirty");
        await File.WriteAllTextAsync(Path.Combine(detail.Bench!.Path, "dirty.txt"), "uncommitted");

        var finished = await session.Orders.FinishAsync(
            new FinishOrderRequest(detail.Number, FinishDisposition.Served));

        Assert.False(finished.IsSuccess);
        Assert.Equal(KitchenErrorCode.BenchNotClean, finished.Error!.Code);
        var benches = (await session.Benches.GetAsync(CancellationToken.None)).Value!;
        Assert.Equal(BenchHealth.Dirty, Assert.Single(benches.Benches).Health);
    }

    private Task ExecuteSqlAsync(string sql, long orderNumber)
    {
        using var connection = SqliteConnectionFactory.Open(PathLayout.KitchenDatabasePath(1));
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue("$id", orderNumber);
        command.ExecuteNonQuery();
        return Task.CompletedTask;
    }
}

[Collection("Hosting")]
public class InstanceConformanceTests : HostingTestBase
{
    [Fact]
    public async Task ActivationOwner_ReceivesRequestFromSecondInstance()
    {
        var first = await OpenAsync(Runtime, Root);
        Assert.Equal(KitchenOpenStatus.Opened, first.Status);

        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await using var requests = first.Session!.Activation
            .ReadAsync(cancellation.Token)
            .GetAsyncEnumerator(cancellation.Token);
        var next = requests.MoveNextAsync().AsTask();

        await using var secondScope = Provider.CreateAsyncScope();
        var secondRuntime = secondScope.ServiceProvider.GetRequiredService<IKitchenRuntime>();
        var second = await OpenAsync(secondRuntime, Root);

        Assert.Equal(KitchenOpenStatus.ActivatedExistingInstance, second.Status);
        Assert.True(await next.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.True(requests.Current.RequestedAtUnixMs > 0);
    }

    [Fact]
    public async Task LockedKitchenWithoutActivationEndpoint_FallsBackToKitchenLocked()
    {
        var first = await OpenAsync(Runtime, Root);
        Assert.Equal(KitchenOpenStatus.Opened, first.Status);
        File.Delete(PathLayout.ActivationEndpointPath(1));

        var services = new ServiceCollection();
        services.AddCodeKitchenHosting();
        await using var secondProvider =
            services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        await using var secondScope = secondProvider.CreateAsyncScope();
        var secondRuntime = secondScope.ServiceProvider.GetRequiredService<IKitchenRuntime>();
        var second = await OpenAsync(secondRuntime, Root);

        Assert.Equal(KitchenOpenStatus.Failed, second.Status);
        Assert.Equal(KitchenErrorCode.KitchenLocked, second.Error!.Code);
    }

    [Fact]
    public async Task LinkedWorktree_ResolvesToSameKitchenIdentity()
    {
        var linked = Path.Combine(Root, "..", $"ck-linked-{Guid.NewGuid():N}");
        var added = await Git.RunAsync(["worktree", "add", "-b", "linked", linked], Root);
        Assert.True(added.Success, added.StandardError);
        try
        {
            var first = await OpenAsync(Runtime, Root);
            Assert.Equal(KitchenOpenStatus.Opened, first.Status);
            var firstId = (await Runtime.GetRecentAsync(CancellationToken.None)).Value![0].Id;
            await Runtime.CloseKitchenAsync();

            var second = await OpenAsync(Runtime, linked);
            Assert.Equal(KitchenOpenStatus.Opened, second.Status);
            var recent = await Runtime.GetRecentAsync(CancellationToken.None);
            Assert.Equal(firstId, Assert.Single(recent.Value!).Id);
        }
        finally
        {
            await Git.RunAsync(["worktree", "remove", "--force", linked], Root);
            if (Directory.Exists(linked))
            {
                Directory.Delete(linked, recursive: true);
            }
        }
    }

    [Fact]
    public async Task FailedOpen_DoesNotLeaveKitchenLockedOrHalfBuilt()
    {
        var plain = Path.Combine(Path.GetTempPath(), "ck-plain", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(plain);
        try
        {
            var failed = await OpenAsync(Runtime, plain);
            Assert.Equal(KitchenOpenStatus.Failed, failed.Status);
        }
        finally
        {
            Directory.Delete(plain, recursive: true);
        }

        var opened = await OpenAsync(Runtime, Root);
        Assert.Equal(KitchenOpenStatus.Opened, opened.Status);
    }
}
