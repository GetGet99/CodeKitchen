using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Channels;
using CodeKitchen.Application.Abstractions.Chat;
using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Application.UseCases.Chat;
using CodeKitchen.Application.UseCases.Kitchens;
using CodeKitchen.Contracts.Api;
using CodeKitchen.Contracts.Agents;
using CodeKitchen.Contracts.Benches;
using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Kitchens;
using CodeKitchen.Contracts.Orders;
using CodeKitchen.Contracts.Terminals;
using CodeKitchen.Git;
using CodeKitchen.Hosting;
using CodeKitchen.Platform;
using CodeKitchen.Storage.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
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
        Provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        Scope = Provider.CreateAsyncScope();
        Runtime = Scope.ServiceProvider.GetRequiredService<IKitchenRuntime>();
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

    protected async Task RunGitInAsync(string workingDirectory, string[] args)
    {
        var result = await Git.RunAsync(args, workingDirectory);
        Assert.True(result.Success, $"git {string.Join(' ', args)} failed: {result.StandardError}");
    }

    protected string Home { get; }

    protected string Root { get; }

    protected ServiceProvider Provider { get; }

    protected AsyncServiceScope Scope { get; }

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
        await Scope.DisposeAsync();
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
        await using var secondProvider =
            services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        await using var secondScope = secondProvider.CreateAsyncScope();
        var secondRuntime = secondScope.ServiceProvider.GetRequiredService<IKitchenRuntime>();
        var second = await OpenAsync(secondRuntime, Root);

        Assert.Equal(KitchenOpenStatus.ActivatedExistingInstance, second.Status);
        Assert.Null(second.Session);
    }

    [Fact]
    public async Task SeparateRuntimeScopes_CanKeepDifferentKitchensOpen()
    {
        var secondRoot = Path.Combine(Path.GetTempPath(), "ck-repo", Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(secondRoot);
            await RunGitInAsync(secondRoot, ["init", "-b", "main"]);
            await RunGitInAsync(secondRoot, ["config", "user.email", "test@codekitchen.local"]);
            await RunGitInAsync(secondRoot, ["config", "user.name", "CodeKitchen Test"]);
            await File.WriteAllTextAsync(Path.Combine(secondRoot, "README.md"), "hello\n");
            await RunGitInAsync(secondRoot, ["add", "."]);
            await RunGitInAsync(secondRoot, ["commit", "-m", "initial"]);

            await using var secondScope = Provider.CreateAsyncScope();
            var secondRuntime = secondScope.ServiceProvider.GetRequiredService<IKitchenRuntime>();
            Assert.NotSame(Runtime, secondRuntime);

            try
            {
                var first = await OpenAsync(Runtime, Root);
                var second = await OpenAsync(secondRuntime, secondRoot);

                Assert.Equal(KitchenOpenStatus.Opened, first.Status);
                Assert.Equal(KitchenOpenStatus.Opened, second.Status);

                var setup = await second.Session!.Setup.SaveSetupAsync(
                    new SaveKitchenSetupRequest("main", "", 15, 20, null),
                    CancellationToken.None);
                Assert.True(setup.IsSuccess, setup.Error?.Message);

                await Runtime.CloseKitchenAsync();

                var board = await second.Session.Board.GetAsync(CancellationToken.None);
                Assert.True(board.IsSuccess, board.Error?.Message);
            }
            finally
            {
                await secondRuntime.CloseKitchenAsync();
            }
        }
        finally
        {
            try
            {
                await Runtime.CloseKitchenAsync();
            }
            finally
            {
                if (Directory.Exists(secondRoot))
                {
                    Directory.Delete(secondRoot, recursive: true);
                }
            }
        }
    }

    [Fact]
    public async Task CloseKitchen_ReleasesLeaseSoReopenWorks()
    {
        var first = await OpenAsync(Runtime, Root);
        Assert.Equal(KitchenOpenStatus.Opened, first.Status);
        await Runtime.CloseKitchenAsync();

        var services = new ServiceCollection();
        services.AddCodeKitchenHosting();
        await using var secondProvider =
            services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        await using var secondScope = secondProvider.CreateAsyncScope();
        var secondRuntime = secondScope.ServiceProvider.GetRequiredService<IKitchenRuntime>();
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
public sealed class ChatCoordinatorTests : HostingTestBase
{
    [Fact]
    public async Task FailedAgentShutdownKeepsTheBenchReservedAndCanBeRetried()
    {
        var kitchenSession = await OpenAndSetupAsync();
        var activeOrder = await CreateAndStartAsync(kitchenSession, "Agent shutdown");
        var factory = new SqliteUnitOfWorkFactory(PathLayout.KitchenDatabasePath(1));
        var agentSession = new FakeAgentSession { FailDispose = true };
        await using var coordinator = new ChatCoordinator(
            factory,
            new FakeAgentProfilesApi(),
            new FakeAgentProvider(agentSession),
            new SystemClock(),
            new FileSystem(),
            new ChatSessionQueries(factory),
            NullLogger<ChatCoordinator>.Instance);
        var preparation = await coordinator.PrepareSessionAsync(
            new CreateChatSessionRequest(activeOrder.Number, "profile-1"),
            CancellationToken.None);
        var created = await coordinator.CreateSessionAsync(
            preparation.Value!.PreparationId,
            acceptRestoreWarning: false,
            CancellationToken.None);
        Assert.True(created.IsSuccess, created.Error?.Message);

        var blocked = await coordinator.AcquireFinishGuardAsync(activeOrder.Number, CancellationToken.None);
        Assert.False(blocked.IsSuccess);
        Assert.Equal(1, agentSession.DisposeCalls);
        var unavailable = await coordinator.GetSessionAsync(created.Value!.Id, CancellationToken.None);
        Assert.Equal(ChatSessionStatus.Unavailable, unavailable.Value!.Status);
        var stillActive = await kitchenSession.Orders.GetAsync(activeOrder.Number, CancellationToken.None);
        Assert.Equal(OrderStatus.Active, stillActive.Value!.Status);
        Assert.NotNull(stillActive.Value.Bench);

        agentSession.FailDispose = false;
        var retry = await coordinator.AcquireFinishGuardAsync(activeOrder.Number, CancellationToken.None);

        Assert.True(retry.IsSuccess, retry.Error?.Message);
        Assert.Equal(2, agentSession.DisposeCalls);
        await retry.Value!.DisposeAsync();
    }

    [Fact]
    public async Task ListSessionsMarksDetachedWorkingSessionsInterrupted()
    {
        var kitchenSession = await OpenAndSetupAsync();
        var activeOrder = await CreateAndStartAsync(kitchenSession, "Interrupted chat");
        var factory = new SqliteUnitOfWorkFactory(PathLayout.KitchenDatabasePath(1));
        var now = DateTimeOffset.UtcNow;
        var record = new ChatSessionRecord(
            "session-interrupted",
            activeOrder.Number,
            "profile-1",
            "Test agent",
            "external-session",
            "Interrupted session",
            ChatSessionStatus.NeedsPermission,
            false,
            new ChatCapabilities(true, true, true, true, false, false, true, false, false, false, false, false),
            now,
            now);
        await using (var uow = await factory.BeginAsync(false, CancellationToken.None))
        {
            await uow.ChatSessions.InsertAsync(record, CancellationToken.None);
            await uow.CommitAsync(CancellationToken.None);
        }

        await using var coordinator = new ChatCoordinator(
            factory,
            new FakeAgentProfilesApi(),
            new FakeAgentProvider(new FakeAgentSession()),
            new SystemClock(),
            new FileSystem(),
            new ChatSessionQueries(factory),
            NullLogger<ChatCoordinator>.Instance);

        var sessions = await coordinator.ListSessionsAsync(activeOrder.Number, CancellationToken.None);

        Assert.True(sessions.IsSuccess, sessions.Error?.Message);
        Assert.Equal(ChatSessionStatus.Interrupted, Assert.Single(sessions.Value!).Status);
        var persisted = await coordinator.GetSessionAsync(record.Id, CancellationToken.None);
        Assert.Equal(ChatSessionStatus.Interrupted, persisted.Value!.Status);
    }

    [Fact]
    public async Task FinishGuardReconcilesDetachedWorkingSessionsBeforeCheckingActivity()
    {
        var kitchenSession = await OpenAndSetupAsync();
        var activeOrder = await CreateAndStartAsync(kitchenSession, "Detached session");
        var factory = new SqliteUnitOfWorkFactory(PathLayout.KitchenDatabasePath(1));
        var now = DateTimeOffset.UtcNow;
        var record = new ChatSessionRecord(
            "session-detached",
            activeOrder.Number,
            "profile-1",
            "Test agent",
            "external-session",
            "Detached session",
            ChatSessionStatus.Working,
            false,
            new ChatCapabilities(true, true, true, true, false, false, true, false, false, false, false, false),
            now,
            now);
        await using (var uow = await factory.BeginAsync(false, CancellationToken.None))
        {
            await uow.ChatSessions.InsertAsync(record, CancellationToken.None);
            await uow.CommitAsync(CancellationToken.None);
        }

        await using var coordinator = new ChatCoordinator(
            factory,
            new FakeAgentProfilesApi(),
            new FakeAgentProvider(new FakeAgentSession()),
            new SystemClock(),
            new FileSystem(),
            new ChatSessionQueries(factory),
            NullLogger<ChatCoordinator>.Instance);

        var guard = await coordinator.AcquireFinishGuardAsync(activeOrder.Number, CancellationToken.None);

        Assert.True(guard.IsSuccess, guard.Error?.Message);
        var summary = await coordinator.GetSessionAsync(record.Id, CancellationToken.None);
        Assert.Equal(ChatSessionStatus.Interrupted, summary.Value!.Status);
        await guard.Value!.DisposeAsync();
    }

    [Fact]
    public async Task FailedPreparationShutdownRetainsOwnershipForRetry()
    {
        var kitchenSession = await OpenAndSetupAsync();
        var activeOrder = await CreateAndStartAsync(kitchenSession, "Preparation shutdown");
        var factory = new SqliteUnitOfWorkFactory(PathLayout.KitchenDatabasePath(1));
        var provider = new FakeAgentProvider(new FakeAgentSession());
        await using var coordinator = new ChatCoordinator(
            factory,
            new FakeAgentProfilesApi(),
            provider,
            new SystemClock(),
            new FileSystem(),
            new ChatSessionQueries(factory),
            NullLogger<ChatCoordinator>.Instance);
        var preparation = await coordinator.PrepareSessionAsync(
            new CreateChatSessionRequest(activeOrder.Number, "profile-1"),
            CancellationToken.None);
        Assert.True(preparation.IsSuccess, preparation.Error?.Message);
        provider.Preparation!.FailDispose = true;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            coordinator.AcquireFinishGuardAsync(activeOrder.Number, CancellationToken.None));
        Assert.Equal(1, provider.Preparation.DisposeCalls);

        provider.Preparation.FailDispose = false;
        var guard = await coordinator.AcquireFinishGuardAsync(activeOrder.Number, CancellationToken.None);

        Assert.True(guard.IsSuccess, guard.Error?.Message);
        Assert.Equal(2, provider.Preparation.DisposeCalls);
        await guard.Value!.DisposeAsync();
    }

    [Fact]
    public async Task CreatesStreamsAndClosesSessionBeforeFinishGuardIsReleased()
    {
        var kitchenSession = await OpenAndSetupAsync();
        var activeOrder = await CreateAndStartAsync(kitchenSession, "Chat lifecycle");
        var factory = new SqliteUnitOfWorkFactory(PathLayout.KitchenDatabasePath(1));
        var agentSession = new FakeAgentSession();
        var provider = new FakeAgentProvider(agentSession);
        var profiles = new FakeAgentProfilesApi();
        await using var coordinator = new ChatCoordinator(
            factory,
            profiles,
            provider,
            new SystemClock(),
            new FileSystem(),
            new ChatSessionQueries(factory),
            NullLogger<ChatCoordinator>.Instance);
        using var statusCancellation = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await using var statusUpdates = coordinator
            .SubscribeOrderStatusAsync(statusCancellation.Token)
            .GetAsyncEnumerator();
        var nextStatusUpdate = statusUpdates.MoveNextAsync().AsTask();

        var preparation = await coordinator.PrepareSessionAsync(
            new CreateChatSessionRequest(activeOrder.Number, "profile-1"),
            CancellationToken.None);
        Assert.True(preparation.IsSuccess, preparation.Error?.Message);
        Assert.Null(preparation.Value!.RestoreWarning);

        var created = await coordinator.CreateSessionAsync(
            preparation.Value.PreparationId,
            acceptRestoreWarning: false,
            CancellationToken.None);
        Assert.True(created.IsSuccess, created.Error?.Message);
        Assert.True(await nextStatusUpdate);
        Assert.Equal(activeOrder.Number, statusUpdates.Current.OrderNumber);

        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await using var events = coordinator.SubscribeAsync(created.Value!.Id, cancellation.Token).GetAsyncEnumerator();
        var sent = await coordinator.SendPromptAsync(
            new ChatPromptRequest(created.Value.Id, "Inspect the order"),
            cancellation.Token);
        Assert.True(sent.IsSuccess, sent.Error?.Message);

        var blocked = await coordinator.AcquireFinishGuardAsync(activeOrder.Number, CancellationToken.None);
        Assert.False(blocked.IsSuccess);
        Assert.Equal(KitchenErrorCode.ChatLifecycleBlocked, blocked.Error!.Code);

        agentSession.CompleteTurn();
        var completed = false;
        while (await events.MoveNextAsync())
        {
            if (events.Current is ChatTurnChanged { Status: ChatTurnStatus.Completed })
            {
                completed = true;
                break;
            }
        }

        Assert.True(completed);
        var summary = await coordinator.GetSessionAsync(created.Value.Id, CancellationToken.None);
        Assert.True(summary.IsSuccess, summary.Error?.Message);
        Assert.Equal(ChatSessionStatus.Idle, summary.Value!.Status);
        Assert.True(summary.Value.LastTurnCompleted);

        var guard = await coordinator.AcquireFinishGuardAsync(activeOrder.Number, CancellationToken.None);
        Assert.True(guard.IsSuccess, guard.Error?.Message);
        await using (guard.Value!)
        {
            Assert.True(agentSession.CloseCalled);
            Assert.True(agentSession.IsDisposed);
        }
    }

    [Fact]
    public async Task OpensAndChangesAdvertisedSessionConfigurationOptions()
    {
        var kitchenSession = await OpenAndSetupAsync();
        var activeOrder = await CreateAndStartAsync(kitchenSession, "Configurable chat");
        var factory = new SqliteUnitOfWorkFactory(PathLayout.KitchenDatabasePath(1));
        var agentSession = new FakeAgentSession
        {
            Capabilities = new ChatCapabilities(
                true, true, true, true, false, false, true, false, true, false, false, false),
            ConfigurationOptions =
            [
                new ChatConfigurationOption(
                    "model",
                    "Model",
                    null,
                    "model",
                    "model-1",
                    [
                        new ChatConfigurationValue("model-1", "Model 1", null, null),
                        new ChatConfigurationValue("model-2", "Model 2", null, null)
                    ])
            ]
        };
        await using var coordinator = new ChatCoordinator(
            factory,
            new FakeAgentProfilesApi(),
            new FakeAgentProvider(agentSession),
            new SystemClock(),
            new FileSystem(),
            new ChatSessionQueries(factory),
            NullLogger<ChatCoordinator>.Instance);
        var preparation = await coordinator.PrepareSessionAsync(
            new CreateChatSessionRequest(activeOrder.Number, "profile-1"),
            CancellationToken.None);
        var created = await coordinator.CreateSessionAsync(
            preparation.Value!.PreparationId,
            acceptRestoreWarning: false,
            CancellationToken.None);
        Assert.True(created.IsSuccess, created.Error?.Message);

        var opened = await coordinator.OpenSessionAsync(created.Value!.Id, CancellationToken.None);
        Assert.Equal("model-1", Assert.Single(opened.Value!).CurrentValue);
        var changed = await coordinator.SetConfigurationOptionAsync(
            created.Value.Id,
            new ChatConfigurationSetting("model", "model-2"),
            CancellationToken.None);

        Assert.True(changed.IsSuccess, changed.Error?.Message);
        Assert.Equal("model-2", Assert.Single(changed.Value!).CurrentValue);
        Assert.Equal(
            new ChatConfigurationSetting("model", "model-2"),
            Assert.Single(agentSession.ConfigurationChanges));
    }

    private sealed class FakeAgentProfilesApi : IAgentProfilesApi
    {
        private static AgentProfile Profile { get; } =
            new("profile-1", "Test agent", "/agent", []);

        public Task<Result<IReadOnlyList<AgentProfile>>> ListAsync(CancellationToken ct) =>
            Task.FromResult(Result<IReadOnlyList<AgentProfile>>.Ok([Profile]));

        public Task<Result<AgentProfile>> SaveAsync(AgentProfile profile, CancellationToken ct) =>
            Task.FromResult(Result<AgentProfile>.Ok(profile));

        public Task<Result> RemoveAsync(string id, CancellationToken ct) =>
            Task.FromResult(Result.Ok());
    }

    private sealed class FakeAgentProvider(FakeAgentSession session) : IAgentProvider
    {
        public FakeAgentPreparation? Preparation { get; private set; }

        public Task<Result<IAgentPreparation>> PrepareAsync(
            AgentProfile profile,
            string workingDirectory,
            CancellationToken ct)
        {
            Preparation = new FakeAgentPreparation(session);
            return Task.FromResult(Result<IAgentPreparation>.Ok(Preparation));
        }
    }

    private sealed class FakeAgentPreparation(FakeAgentSession session) : IAgentPreparation
    {
        public bool FailDispose { get; set; }

        public int DisposeCalls { get; private set; }

        public ChatCapabilities Capabilities => session.Capabilities;

        public IReadOnlyList<string> AuthenticationMethods => [];

        public Task<Result<IAgentSession>> CreateSessionAsync(string workingDirectory, CancellationToken ct) =>
            Task.FromResult(Result<IAgentSession>.Ok(session));

        public Task<Result<IAgentSession>> RestoreSessionAsync(
            string externalSessionId,
            string workingDirectory,
            bool replayHistory,
            CancellationToken ct) =>
            Task.FromResult(Result<IAgentSession>.Ok(session));

        public ValueTask DisposeAsync()
        {
            DisposeCalls++;
            if (FailDispose)
            {
                throw new InvalidOperationException("The prepared agent process is still running.");
            }

            return ValueTask.CompletedTask;
        }
    }

    private sealed class FakeAgentSession : IAgentSession
    {
        private readonly Channel<ChatEvent> _events = Channel.CreateUnbounded<ChatEvent>();

        public string ExternalSessionId => "external-session";

        public ChatCapabilities Capabilities { get; set; } =
            new(true, true, true, true, false, false, false, false, false, false, false, false);

        public IReadOnlyList<ChatConfigurationOption> ConfigurationOptions { get; set; } = [];

        public List<ChatConfigurationSetting> ConfigurationChanges { get; } = [];

        public bool CloseCalled { get; private set; }

        public bool IsDisposed { get; private set; }

        public bool FailDispose { get; set; }

        public int DisposeCalls { get; private set; }

        public async IAsyncEnumerable<ChatEvent> ReadEventsAsync(
            [EnumeratorCancellation] CancellationToken ct)
        {
            await foreach (var chatEvent in _events.Reader.ReadAllAsync(ct))
            {
                yield return chatEvent;
            }
        }

        public Task<Result> PromptAsync(string text, CancellationToken ct) =>
            Task.FromResult(Result.Ok());

        public Task<Result> CancelTurnAsync(CancellationToken ct) =>
            Task.FromResult(Result.Ok());

        public Task<Result<IReadOnlyList<ChatConfigurationOption>>> SetConfigurationOptionAsync(
            ChatConfigurationSetting setting,
            CancellationToken ct)
        {
            ConfigurationChanges.Add(setting);
            ConfigurationOptions = ConfigurationOptions
                .Select(option => option.Id == setting.Id ? option with { CurrentValue = setting.Value } : option)
                .ToArray();
            return Task.FromResult(Result<IReadOnlyList<ChatConfigurationOption>>.Ok(ConfigurationOptions));
        }

        public Task<Result> RespondToPermissionAsync(string requestId, string optionId, CancellationToken ct) =>
            Task.FromResult(Result.Ok());

        public Task<Result> CloseAsync(CancellationToken ct)
        {
            CloseCalled = true;
            return Task.FromResult(Result.Ok());
        }

        public void CompleteTurn() =>
            _events.Writer.TryWrite(new ChatTurnChanged(
                ExternalSessionId,
                DateTimeOffset.UtcNow,
                ChatTurnStatus.Completed,
                null));

        public ValueTask DisposeAsync()
        {
            DisposeCalls++;
            if (FailDispose)
            {
                throw new InvalidOperationException("The agent process is still running.");
            }

            IsDisposed = true;
            _events.Writer.TryComplete();
            return ValueTask.CompletedTask;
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

    [Fact]
    public async Task Terminal_StartsInActiveBenchAndFinishWaitsForItsProcessExit()
    {
        var session = await OpenAndSetupAsync();
        var order = await CreateAndStartAsync(session, "Terminal session");
        var started = await session.Terminals.StartAsync(
            order.Number,
            new TerminalSize(80, 24),
            CancellationToken.None);

        Assert.True(started.IsSuccess, started.Error?.Message);
        var terminal = started.Value!;
        var outputTask = ReadUntilAsync(terminal, order.Bench!.Path, TimeSpan.FromSeconds(10));
        Assert.True(terminal.TryWrite(Encoding.UTF8.GetBytes("pwd\r")));
        Assert.True(await outputTask);

        var finished = await session.Orders.FinishAsync(
            new FinishOrderRequest(order.Number, FinishDisposition.Served));

        Assert.True(finished.IsSuccess, finished.Error?.Message);
        Assert.Equal(TerminalSessionState.Exited, terminal.State);
        Assert.False(terminal.TryWrite(Encoding.UTF8.GetBytes("exit\r")));
    }

    [Fact]
    public async Task Terminal_FinishStopsBackgroundProcessesInItsShellSession()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        var session = await OpenAndSetupAsync();
        var order = await CreateAndStartAsync(session, "Terminal process tree");
        var started = await session.Terminals.StartAsync(
            order.Number,
            new TerminalSize(80, 24),
            CancellationToken.None);

        Assert.True(started.IsSuccess, started.Error?.Message);
        var terminal = started.Value!;
        Assert.True(terminal.TryWrite(Encoding.UTF8.GetBytes("sleep 60 & echo CK_CHILD_PID=$!\r")));
        var processId = await ReadProcessIdAsync(terminal, TimeSpan.FromSeconds(10));
        Assert.True(processId > 0);

        var finished = await session.Orders.FinishAsync(
            new FinishOrderRequest(order.Number, FinishDisposition.Served));

        Assert.True(finished.IsSuccess, finished.Error?.Message);
        Assert.True(await WaitForProcessExitAsync(processId, TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public async Task Terminal_CannotStartForAnOrderWithoutAnActiveBench()
    {
        var session = await OpenAndSetupAsync();
        var created = await session.Orders.CreateAsync(new CreateOrderRequest("Planned terminal"), CancellationToken.None);

        var started = await session.Terminals.StartAsync(
            created.Value!.Number,
            new TerminalSize(80, 24),
            CancellationToken.None);

        Assert.False(started.IsSuccess);
        Assert.Equal(KitchenErrorCode.InvalidOrderState, started.Error!.Code);
    }

    [Fact]
    public async Task Terminal_CannotConnectThroughAnotherOrdersWorkspace()
    {
        var session = await OpenAndSetupAsync();
        var firstOrder = await CreateAndStartAsync(session, "First terminal order");
        var secondOrder = await CreateAndStartAsync(session, "Second terminal order");
        var started = await session.Terminals.StartAsync(
            firstOrder.Number,
            new TerminalSize(80, 24),
            CancellationToken.None);
        Assert.True(started.IsSuccess, started.Error?.Message);

        var connected = await session.Terminals.ConnectAsync(
            secondOrder.Number,
            started.Value!.Id,
            CancellationToken.None);

        Assert.False(connected.IsSuccess);
        Assert.Equal(KitchenErrorCode.TerminalSessionNotFound, connected.Error!.Code);
    }

    [Fact]
    public async Task Terminal_KitchenShutdownCanResumeAfterFailure()
    {
        var session = await OpenAndSetupAsync();
        var order = await CreateAndStartAsync(session, "Terminal shutdown retry");
        var stopped = await session.Terminals.StopAllAsync(CancellationToken.None);
        Assert.True(stopped.IsSuccess, stopped.Error?.Message);

        var resumed = await session.Terminals.ResumeAfterShutdownFailureAsync(CancellationToken.None);
        Assert.True(resumed.IsSuccess, resumed.Error?.Message);

        var started = await session.Terminals.StartAsync(
            order.Number,
            new TerminalSize(80, 24),
            CancellationToken.None);
        Assert.True(started.IsSuccess, started.Error?.Message);
    }

    [Fact]
    public async Task Terminal_KitchenCloseCompletesWithUndeliveredOutput()
    {
        if (!OperatingSystem.IsLinux())
        {
            return;
        }

        var session = await OpenAndSetupAsync();
        var order = await CreateAndStartAsync(session, "Terminal output shutdown");
        var started = await session.Terminals.StartAsync(
            order.Number,
            new TerminalSize(80, 24),
            CancellationToken.None);
        Assert.True(started.IsSuccess, started.Error?.Message);
        Assert.True(started.Value!.TryWrite(Encoding.UTF8.GetBytes("yes\r")));
        await Task.Delay(TimeSpan.FromMilliseconds(500));

        var stopped = await session.Terminals.StopAllAsync(CancellationToken.None);
        Assert.True(stopped.IsSuccess, stopped.Error?.Message);

        await Runtime.CloseKitchenAsync().WaitAsync(TimeSpan.FromSeconds(10));
    }

    private static async Task<bool> ReadUntilAsync(
        ITerminalSessionConnection terminal,
        string expected,
        TimeSpan timeout)
    {
        using var cts = new CancellationTokenSource(timeout);
        var text = new StringBuilder();
        await foreach (var chunk in terminal.ReadOutputAsync(cts.Token))
        {
            text.Append(Encoding.UTF8.GetString(chunk.Span));
            if (text.ToString().Contains(expected, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static async Task<int> ReadProcessIdAsync(
        ITerminalSessionConnection terminal,
        TimeSpan timeout)
    {
        using var cts = new CancellationTokenSource(timeout);
        var text = new StringBuilder();
        await foreach (var chunk in terminal.ReadOutputAsync(cts.Token))
        {
            text.Append(Encoding.UTF8.GetString(chunk.Span));
            var marker = text.ToString().LastIndexOf("CK_CHILD_PID=", StringComparison.Ordinal);
            if (marker < 0)
            {
                continue;
            }

            var digits = new string(text.ToString()[(marker + "CK_CHILD_PID=".Length)..]
                .TakeWhile(char.IsDigit)
                .ToArray());
            if (int.TryParse(digits, out var processId))
            {
                return processId;
            }
        }

        return 0;
    }

    private static async Task<bool> WaitForProcessExitAsync(int processId, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            var statPath = $"/proc/{processId}/stat";
            try
            {
                if (!File.Exists(statPath))
                {
                    return true;
                }

                var stat = await File.ReadAllTextAsync(statPath);
                var closingParenthesis = stat.LastIndexOf(')');
                if (closingParenthesis >= 0
                    && closingParenthesis + 2 < stat.Length
                    && stat[closingParenthesis + 2] is 'Z' or 'X')
                {
                    return true;
                }
            }
            catch (FileNotFoundException)
            {
                return true;
            }

            await Task.Delay(50);
        }

        return false;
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

public class AgentProfileApiTests : HostingTestBase
{
    [Fact]
    public async Task Profiles_AreAvailableWithoutAnOpenKitchenAndPersistAcrossKitchenLifecycle()
    {
        var saved = await Runtime.AgentProfiles.SaveAsync(
            new AgentProfile("profile-1", "Local agent", "/usr/bin/agent", ["--mode", "safe mode"]),
            CancellationToken.None);
        Assert.True(saved.IsSuccess, saved.Error?.Message);

        var opened = await OpenAsync(Runtime, Root);
        Assert.Equal(KitchenOpenStatus.Opened, opened.Status);
        await Runtime.CloseKitchenAsync();

        var loaded = await Runtime.AgentProfiles.ListAsync(CancellationToken.None);
        Assert.True(loaded.IsSuccess, loaded.Error?.Message);
        var profile = Assert.Single(loaded.Value!);
        Assert.Equal("profile-1", profile.Id);
        Assert.Equal("Local agent", profile.DisplayName);
        Assert.Equal(new[] { "--mode", "safe mode" }, profile.Arguments);

        var removed = await Runtime.AgentProfiles.RemoveAsync(profile.Id, CancellationToken.None);
        Assert.True(removed.IsSuccess, removed.Error?.Message);
    }

    [Fact]
    public async Task Save_RejectsMissingExecutableAndName()
    {
        var result = await Runtime.AgentProfiles.SaveAsync(
            new AgentProfile("profile-1", " ", " ", []),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(KitchenErrorCode.AgentProfileInvalid, result.Error!.Code);
    }
}
