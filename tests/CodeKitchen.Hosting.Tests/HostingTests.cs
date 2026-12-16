using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Application.UseCases.Kitchens;
using CodeKitchen.Contracts.Api;
using CodeKitchen.Contracts.Benches;
using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Kitchens;
using CodeKitchen.Contracts.Orders;
using CodeKitchen.Git;
using CodeKitchen.Hosting;
using CodeKitchen.Platform;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CodeKitchen.Hosting.Tests;

[CollectionDefinition("Hosting", DisableParallelization = true)]
public class HostingCollection;

[Collection("Hosting")]
public class HostingTestBase : IAsyncLifetime
{
    protected HostingTestBase()
    {
        Home = Path.Combine(Path.GetTempPath(), "ck-home", Guid.NewGuid().ToString("N"));
        Root = Path.Combine(Path.GetTempPath(), "ck-repo", Guid.NewGuid().ToString("N"));

        Environment.SetEnvironmentVariable("CODEKITCHEN_HOME", Home);

        var services = new ServiceCollection();
        services.AddCodeKitchenHosting();
        Provider = services.BuildServiceProvider();
        Runtime = Provider.GetRequiredService<IKitchenRuntime>();
        PathLayout = Provider.GetRequiredService<IKitchenPathLayout>();

        var processRunner = new ProcessRunner();
        Git = new GitProcess(processRunner);
        Shell = new ShellRunner(processRunner);
    }

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(Root);
        await RunGitAsync(["init", "-b", "main"]);
        await RunGitAsync(["config", "user.email", "test@codekitchen.local"]);
        await RunGitAsync(["config", "user.name", "CodeKitchen Test"]);
        await File.WriteAllTextAsync(Path.Combine(Root, "README.md"), "hello\n");
        await RunGitAsync(["add", "."]);
        await RunGitAsync(["commit", "-m", "initial"]);
    }

    private async Task RunGitAsync(string[] args)
    {
        var result = await Git.RunAsync(args, Root);
        Assert.True(result.Success, $"git {string.Join(' ', args)} failed: {result.StandardError}");
    }

    protected string Home { get; }

    protected string Root { get; }

    protected ServiceProvider Provider { get; }

    protected IKitchenRuntime Runtime { get; }

    protected IKitchenPathLayout PathLayout { get; }

    protected GitProcess Git { get; }

    protected IShellRunner Shell { get; }

    protected static async Task<KitchenOpenResult> OpenAsync(IKitchenRuntime runtime, string folder) =>
        await runtime.OpenKitchenAsync(folder, CancellationToken.None);

    protected async Task<IKitchenSession> OpenAndSetupAsync()
    {
        var opened = await OpenAsync(Runtime, Root);
        Assert.Equal(KitchenOpenStatus.Opened, opened.Status);
        var session = opened.Session!;

        var saved = await session.Setup.SaveSetupAsync(
            new SaveKitchenSetupRequest("main", "", 15, 20, null),
            CancellationToken.None);
        Assert.True(saved.IsSuccess, saved.Error?.Message);
        return session;
    }

    protected async Task<OrderDetail> CreateAndStartAsync(IKitchenSession session, string title = "Task")
    {
        var created = await session.Orders.CreateAsync(new CreateOrderRequest(title), CancellationToken.None);
        Assert.True(created.IsSuccess, created.Error?.Message);
        var started = await session.Orders.StartAsync(new StartOrderRequest(created.Value!.Number, "main"));
        Assert.True(started.IsSuccess, started.Error?.Message);
        return started.Value!;
    }

    public async Task DisposeAsync()
    {
        Environment.SetEnvironmentVariable("CODEKITCHEN_HOME", null);
        await Provider.DisposeAsync();
        try
        {
            Directory.Delete(Home, recursive: true);
        }
        catch
        {
        }

        try
        {
            Directory.Delete(Root, recursive: true);
        }
        catch
        {
        }
    }
}

[Collection("Hosting")]
public class KitchenOpenTests : HostingTestBase
{
    [Fact]
    public async Task GetRecent_InitializesGlobalDatabaseOnFirstRun()
    {
        var recent = await Runtime.GetRecentAsync(CancellationToken.None);

        Assert.True(recent.IsSuccess);
        Assert.Empty(recent.Value!);
        Assert.True(File.Exists(PathLayout.GlobalDatabasePath));
    }

    [Fact]
    public async Task OpenKitchen_MigratesGlobalDatabaseAndAddsKitchen()
    {
        var opened = await OpenAsync(Runtime, Root);
        Assert.True(opened.Status == KitchenOpenStatus.Opened, $"status={opened.Status} error={opened.Error?.Message} detail={opened.Error?.Detail}");
        Assert.NotNull(opened.Session);
        Assert.True(File.Exists(PathLayout.GlobalDatabasePath));
        Assert.True(Directory.Exists(PathLayout.KitchenDirectory(1)));
        Assert.True(File.Exists(PathLayout.KitchenDatabasePath(1)));
        Assert.True(File.Exists(PathLayout.LockPath(1)));

        var recent = await Runtime.GetRecentAsync(CancellationToken.None);
        Assert.True(recent.IsSuccess);
        Assert.Single(recent.Value!);
        Assert.Equal(Path.GetFullPath(Root), recent.Value![0].RepositoryRoot);
    }

    [Fact]
    public async Task OpenKitchen_WithoutSetup_RejectsOrderCreation()
    {
        var opened = await OpenAsync(Runtime, Root);
        Assert.Equal(KitchenOpenStatus.Opened, opened.Status);
        var created = await opened.Session!.Orders.CreateAsync(new CreateOrderRequest("Task"), CancellationToken.None);
        Assert.False(created.IsSuccess);
        Assert.Equal(KitchenErrorCode.SetupRequired, created.Error!.Code);

        var board = await opened.Session.Board.GetAsync(CancellationToken.None);
        Assert.False(board.IsSuccess);
        Assert.Equal(KitchenErrorCode.SetupRequired, board.Error!.Code);
    }

    [Fact]
    public async Task OpenKitchen_SameFolderReusesIdAndReopens()
    {
        var first = await OpenAsync(Runtime, Root);
        var firstId = (await Runtime.GetRecentAsync(CancellationToken.None)).Value![0].Id;

        await Runtime.CloseKitchenAsync();
        var second = await OpenAsync(Runtime, Root);
        Assert.Equal(KitchenOpenStatus.Opened, second.Status);

        var recent = await Runtime.GetRecentAsync(CancellationToken.None);
        Assert.Equal(firstId, recent.Value![0].Id);
    }

    [Fact]
    public async Task SecondInstance_ActivatesExistingInsteadOfOpening()
    {
        var first = await OpenAsync(Runtime, Root);
        Assert.Equal(KitchenOpenStatus.Opened, first.Status);

        var services = new ServiceCollection();
        services.AddCodeKitchenHosting();
        using var secondProvider = services.BuildServiceProvider();
        var secondRuntime = secondProvider.GetRequiredService<IKitchenRuntime>();
        var second = await OpenAsync(secondRuntime, Root);

        Assert.Equal(KitchenOpenStatus.ActivatedExistingInstance, second.Status);
        Assert.Null(second.Session);
    }

    [Fact]
    public async Task CloseKitchen_ReleasesLeaseSoReopenWorks()
    {
        var first = await OpenAsync(Runtime, Root);
        Assert.Equal(KitchenOpenStatus.Opened, first.Status);
        await Runtime.CloseKitchenAsync();

        var services = new ServiceCollection();
        services.AddCodeKitchenHosting();
        using var secondProvider = services.BuildServiceProvider();
        var secondRuntime = secondProvider.GetRequiredService<IKitchenRuntime>();
        var second = await OpenAsync(secondRuntime, Root);
        Assert.Equal(KitchenOpenStatus.Opened, second.Status);
    }

    [Fact]
    public async Task OpenKitchen_FailsForNonGitFolder()
    {
        var plain = Path.Combine(Path.GetTempPath(), "ck-plain", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(plain);
        try
        {
            var opened = await OpenAsync(Runtime, plain);
            Assert.Equal(KitchenOpenStatus.Failed, opened.Status);
            Assert.Equal(KitchenErrorCode.NotAGitRepository, opened.Error!.Code);
        }
        finally
        {
            Directory.Delete(plain, recursive: true);
        }
    }
}

[Collection("Hosting")]
public class SetupTests : HostingTestBase
{
    [Fact]
    public async Task SaveSetup_ValidatesBaseRef()
    {
        var opened = await OpenAsync(Runtime, Root);
        var session = opened.Session!;

        var invalid = await session.Setup.SaveSetupAsync(
            new SaveKitchenSetupRequest("does-not-exist", "", 15, 20, null),
            CancellationToken.None);
        Assert.False(invalid.IsSuccess);
        Assert.Equal(KitchenErrorCode.BaseRefNotFound, invalid.Error!.Code);

        var profile = await session.Setup.GetProfileAsync(CancellationToken.None);
        Assert.True(profile.IsSuccess);
        Assert.Null(profile.Value);

        var valid = await session.Setup.SaveSetupAsync(
            new SaveKitchenSetupRequest("main", "echo prepared", 10, 12, null),
            CancellationToken.None);
        Assert.True(valid.IsSuccess, valid.Error?.Message);
        Assert.Equal("main", valid.Value!.DefaultBaseRef);
        Assert.Equal("echo prepared", valid.Value.SetupScript);
        Assert.Equal(10, valid.Value.BenchWarningLimit);
        Assert.Equal(12, valid.Value.BenchMaxLimit);
    }

    [Fact]
    public async Task SaveSetup_RejectsInvalidBenchLimits()
    {
        var opened = await OpenAsync(Runtime, Root);
        var session = opened.Session!;
        var result = await session.Setup.SaveSetupAsync(
            new SaveKitchenSetupRequest("main", "", 0, 20, null),
            CancellationToken.None);
        Assert.False(result.IsSuccess);
    }

    [Fact]
    public async Task SaveSetup_LocalBranchWithSlashIsAccepted()
    {
        await Git.RunAsync(["checkout", "-b", "feature/one"], Root);
        var opened = await OpenAsync(Runtime, Root);
        var session = opened.Session!;
        var result = await session.Setup.SaveSetupAsync(
            new SaveKitchenSetupRequest("feature/one", "", 15, 20, null),
            CancellationToken.None);
        Assert.True(result.IsSuccess, result.Error?.Message);
    }
}

[Collection("Hosting")]
public class OrderFlowTests : HostingTestBase
{
    [Fact]
    public async Task CreateStartFinish_EndToEnd()
    {
        var session = await OpenAndSetupAsync();

        var detail = await CreateAndStartAsync(session, "Implement authentication");
        Assert.Equal(OrderStatus.Active, detail.Status);
        Assert.Equal("codekitchen/001-implement-authentication", detail.BranchName);
        Assert.Equal("main", detail.BaseRef);
        Assert.NotNull(detail.Bench);
        Assert.Equal(1, detail.Bench!.Number);
        Assert.True(Directory.Exists(detail.Bench.Path));

        var benchInfo = (await session.Benches.GetAsync(CancellationToken.None)).Value!;
        Assert.Equal(1, benchInfo.Capacity.OwnedBenches);
        Assert.Equal(0, benchInfo.Capacity.AvailableBenches);

        var branchExists = await Git.RunAsync(["show-ref", "--verify", "--quiet", "refs/heads/codekitchen/001-implement-authentication"], Root);
        Assert.True(branchExists.Success);

        var finished = await session.Orders.FinishAsync(new FinishOrderRequest(detail.Number, FinishDisposition.Served));
        Assert.True(finished.IsSuccess, finished.Error?.Message);
        Assert.Equal(OrderStatus.Served, finished.Value!.Status);
        Assert.Null(finished.Value.Bench);

        benchInfo = (await session.Benches.GetAsync(CancellationToken.None)).Value!;
        Assert.Equal(1, benchInfo.Capacity.OwnedBenches);
        Assert.Equal(1, benchInfo.Capacity.AvailableBenches);

        var detached = await Git.RunAsync(["symbolic-ref", "--short", "-q", "HEAD"], detail.Bench!.Path);
        Assert.False(detached.Success);

        var logbook = (await session.Logbook.GetAsync(CancellationToken.None)).Value!;
        Assert.Single(logbook.Finished);
        Assert.Equal(OrderStatus.Served, logbook.Finished[0].Status);
    }

    [Fact]
    public async Task Start_InvalidBaseRef_FailsAndKeepsOrderPlanned()
    {
        var session = await OpenAndSetupAsync();
        var created = await session.Orders.CreateAsync(new CreateOrderRequest("Task"), CancellationToken.None);
        var started = await session.Orders.StartAsync(new StartOrderRequest(created.Value!.Number, "nope"));
        Assert.False(started.IsSuccess);
        Assert.Equal(KitchenErrorCode.BaseRefNotFound, started.Error!.Code);

        var reloaded = await session.Orders.GetAsync(created.Value.Number, CancellationToken.None);
        Assert.Equal(OrderStatus.Planned, reloaded.Value!.Status);
        Assert.Null(reloaded.Value.BranchName);
    }

    [Fact]
    public async Task AbandonPlannedOrder_WithoutBench_Works()
    {
        var session = await OpenAndSetupAsync();
        var created = await session.Orders.CreateAsync(new CreateOrderRequest("Cancelled"), CancellationToken.None);
        var finished = await session.Orders.FinishAsync(new FinishOrderRequest(created.Value!.Number, FinishDisposition.Abandoned));
        Assert.True(finished.IsSuccess, finished.Error?.Message);
        Assert.Equal(OrderStatus.Abandoned, finished.Value!.Status);
    }

    [Fact]
    public async Task StartAtLimit_RefusesNewBench_WhenNoneAvailable()
    {
        var session = await OpenAndSetupAsync();

        // Save setup again with max 1 after two benches would be created; use limit 1.
        await session.Setup.SaveSetupAsync(
            new SaveKitchenSetupRequest("main", "", 1, 1, null),
            CancellationToken.None);

        var first = await CreateAndStartAsync(session, "First");
        Assert.Equal(OrderStatus.Active, first.Status);

        var secondCreated = await session.Orders.CreateAsync(new CreateOrderRequest("Second"), CancellationToken.None);
        var second = await session.Orders.StartAsync(new StartOrderRequest(secondCreated.Value!.Number, "main"));
        Assert.False(second.IsSuccess);
        Assert.Equal(KitchenErrorCode.BenchLimitReached, second.Error!.Code);
    }

    [Fact]
    public async Task AbandonAndDiscard_DirtyBench_ReleasesBench()
    {
        var session = await OpenAndSetupAsync();
        var detail = await CreateAndStartAsync(session, "Dirty work");
        await File.WriteAllTextAsync(Path.Combine(detail.Bench!.Path, "dirty.txt"), "uncommitted");

        var finished = await session.Orders.AbandonAndDiscardAsync(detail.Number);
        Assert.True(finished.IsSuccess, finished.Error?.Message);
        Assert.Equal(OrderStatus.Abandoned, finished.Value!.Status);

        var benches = (await session.Benches.GetAsync(CancellationToken.None)).Value!;
        var bench = benches.Benches.Single();
        Assert.Equal(1, benches.Capacity.AvailableBenches);
        Assert.Null(bench.OrderNumber);
    }

    [Fact]
    public async Task Finish_RefusesDirtyBench()
    {
        var session = await OpenAndSetupAsync();
        var detail = await CreateAndStartAsync(session, "Dirty finish");
        await File.WriteAllTextAsync(Path.Combine(detail.Bench!.Path, "dirty.txt"), "uncommitted");

        var finished = await session.Orders.FinishAsync(new FinishOrderRequest(detail.Number, FinishDisposition.Served));
        Assert.False(finished.IsSuccess);
        Assert.Equal(KitchenErrorCode.BenchNotClean, finished.Error!.Code);

        var reloaded = await session.Orders.GetAsync(detail.Number, CancellationToken.None);
        Assert.Equal(OrderStatus.Active, reloaded.Value!.Status);
    }
}

[Collection("Hosting")]
public class BenchManagementTests : HostingTestBase
{
    [Fact]
    public async Task RemoveBench_DeletesWorktreeAndRow()
    {
        var session = await OpenAndSetupAsync();
        var detail = await CreateAndStartAsync(session, "For removal");
        var benchPath = detail.Bench!.Path;

        await session.Orders.FinishAsync(new FinishOrderRequest(detail.Number, FinishDisposition.Served));
        var removed = await session.Benches.RemoveAsync(new BenchRemovalRequest(detail.Bench.Number, false));
        Assert.True(removed.IsSuccess, removed.Error?.Message);
        Assert.False(Directory.Exists(benchPath));

        var benches = (await session.Benches.GetAsync(CancellationToken.None)).Value!;
        Assert.Empty(benches.Benches);
        Assert.Equal(0, benches.Capacity.OwnedBenches);
    }

    [Fact]
    public async Task ReleaseOwnership_KeepsWorktreeOnDisk()
    {
        var session = await OpenAndSetupAsync();
        var detail = await CreateAndStartAsync(session, "For release");
        var benchPath = detail.Bench!.Path;

        await session.Orders.FinishAsync(new FinishOrderRequest(detail.Number, FinishDisposition.Served));
        var released = await session.Benches.ReleaseOwnershipAsync(detail.Bench.Number);
        Assert.True(released.IsSuccess, released.Error?.Message);
        Assert.True(Directory.Exists(benchPath));

        var benches = (await session.Benches.GetAsync(CancellationToken.None)).Value!;
        Assert.Empty(benches.Benches);
    }

    [Fact]
    public async Task RemoveUnused_RemovesAvailableBenches()
    {
        var session = await OpenAndSetupAsync();
        var detail = await CreateAndStartAsync(session, "Task");
        await session.Orders.FinishAsync(new FinishOrderRequest(detail.Number, FinishDisposition.Served));

        var report = await session.Benches.RemoveUnusedAsync();
        Assert.True(report.IsSuccess, report.Error?.Message);
        Assert.Single(report.Value!.Results);
        Assert.True(report.Value.Results[0].Removed);
    }
}
