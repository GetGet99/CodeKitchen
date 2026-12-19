using System.Runtime.CompilerServices;
using CodeKitchen.Application.Abstractions.Events;
using CodeKitchen.Application.Abstractions.Chat;
using CodeKitchen.Application.Abstractions.Git;
using CodeKitchen.Application.Abstractions.Operations;
using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Application.Abstractions.Terminal;
using CodeKitchen.Application.Domain.Kitchens;
using CodeKitchen.Application.Domain.Operations;
using CodeKitchen.Application.Events;
using CodeKitchen.Application.Operations;
using CodeKitchen.Application.UseCases.Benches;
using CodeKitchen.Application.UseCases.Chat;
using CodeKitchen.Application.UseCases.Git;
using CodeKitchen.Application.UseCases.Kitchens;
using CodeKitchen.Application.UseCases.Orders;
using CodeKitchen.Contracts.Benches;
using CodeKitchen.Contracts.Agents;
using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Events;
using CodeKitchen.Contracts.Git;
using CodeKitchen.Contracts.Kitchens;
using CodeKitchen.Contracts.Orders;
using CodeKitchen.Platform;
using CodeKitchen.Storage.Sqlite;
using Xunit;

namespace CodeKitchen.Application.Tests;

public class ApplicationOrchestrationTests : IAsyncLifetime
{
    private readonly string _root = Path.Combine(
        Path.GetTempPath(),
        "ck-app",
        Guid.NewGuid().ToString("N"));

    private SqliteUnitOfWorkFactory _factory = null!;
    private FakeGit _git = null!;
    private RecordingEvents _events = null!;
    private StartOrderHandler _start = null!;
    private FinishOrderHandler _finish = null!;
    private RemoveBenchHandler _remove = null!;
    private ReleaseBenchOwnershipHandler _release = null!;
    private CreateOrderHandler _create = null!;
    private TestOrderChatLifecycleGuard _chatLifecycle = null!;
    private TestOrderTerminalLifecycleGuard _terminalLifecycle = null!;

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(_root);
        var databasePath = Path.Combine(_root, "kitchen.db");
        var layout = new TestPathLayout(_root);
        new SqliteSchemaMigrator(databasePath, "Migrations.Kitchen", 3).Migrate();
        _factory = new SqliteUnitOfWorkFactory(databasePath);

        var now = DateTimeOffset.UtcNow;
        await using (var setupUow = await _factory.BeginAsync(false, CancellationToken.None))
        {
            var setup = KitchenSetup.New(1, now);
            setup.Apply(new SaveKitchenSetupRequest("main", "", 15, 20, null), now);
            await setupUow.Kitchen.SaveSetupAsync(setup, CancellationToken.None);
            await setupUow.CommitAsync(CancellationToken.None);
        }

        var context = new KitchenContext(
            1,
            "repo",
            _root,
            Path.Combine(_root, ".git"),
            databasePath,
            layout.DefaultBenchRoot(1),
            layout.LogRoot(1),
            new FakeLease());
        var fileSystem = new CodeKitchen.Platform.FileSystem();
        var clock = new SystemClock();
        _git = new FakeGit(fileSystem);
        _events = new RecordingEvents();
        var journal = new OperationJournal(new MemoryLogStore(), layout, context, _events, clock);
        var gate = new SemaphoreGitMutationGate();
        _chatLifecycle = new TestOrderChatLifecycleGuard();
        _terminalLifecycle = new TestOrderTerminalLifecycleGuard();
        var resolver = new BaseRefResolver(_git, _git);
        var safety = new BenchSafetyChecker(_git, layout, fileSystem, context);

        _create = new CreateOrderHandler(_factory, clock, _events);
        _start = new StartOrderHandler(
            _factory,
            _git,
            _git,
            _git,
            journal,
            _events,
            clock,
            layout,
            fileSystem,
            new FakeShellRunner(),
            resolver,
            safety,
            gate,
            context);
        _finish = new FinishOrderHandler(
            _factory,
            _git,
            _git,
            journal,
            _events,
            clock,
            fileSystem,
            safety,
            gate,
            _chatLifecycle,
            _terminalLifecycle);
        _remove = new RemoveBenchHandler(
            _factory,
            _git,
            _git,
            journal,
            _events,
            clock,
            fileSystem,
            layout,
            gate,
            context);
        _release = new ReleaseBenchOwnershipHandler(_factory, _events, clock);
    }

    [Fact]
    public async Task StartOrder_CreatesWorktreeAndOccupiesBench()
    {
        var created = await CreateAsync("Implement auth");
        _events.Published.Clear();

        var started = await _start.ExecuteAsync(new StartOrderRequest(created, "main"));

        Assert.True(started.IsSuccess, started.Error?.Message);
        Assert.Equal(OrderStatus.Active, started.Value!.Status);
        Assert.Equal("codekitchen/001-implement-auth", started.Value.BranchName);
        Assert.NotNull(started.Value.Bench);
        Assert.Equal(BenchState.Occupied, started.Value.Bench!.State);
        Assert.True(Directory.Exists(started.Value.Bench.Path));
        Assert.Collection(
            _events.Published,
            evt => Assert.IsType<OperationChanged>(evt),
            evt => Assert.IsType<OrderChanged>(evt),
            evt => Assert.IsType<BenchChanged>(evt));
        Assert.Contains(_events.Published, evt => evt is OrderChanged { Change: OrderChange.Started });
        Assert.Contains(_events.Published, evt => evt is BenchChanged { Change: BenchChange.Assigned });
        Assert.Single(await ListOperationsAsync());
        Assert.Equal(OperationState.Succeeded, (await ListOperationsAsync())[0].State);
    }

    [Fact]
    public async Task ChatSessionQueries_ReturnMetadataForTheOwningOrder()
    {
        var orderNumber = await CreateAsync("Chat query");
        var createdAt = DateTimeOffset.FromUnixTimeMilliseconds(1_700_000_000_000);
        var capabilities = new ChatCapabilities(
            true, false, true, true, false, false, false, false, false, false, false, false);
        var record = new ChatSessionRecord(
            "session-1",
            orderNumber,
            "profile-1",
            "Agent snapshot",
            "external-1",
            "Initial title",
            ChatSessionStatus.Idle,
            true,
            capabilities,
            createdAt,
            createdAt);
        await using (var uow = await _factory.BeginAsync(false, CancellationToken.None))
        {
            await uow.ChatSessions.InsertAsync(record, CancellationToken.None);
            await uow.CommitAsync(CancellationToken.None);
        }

        var queries = new ChatSessionQueries(_factory);
        var listed = await queries.ListAsync(orderNumber, CancellationToken.None);
        var loaded = await queries.GetAsync(record.Id, CancellationToken.None);

        Assert.True(listed.IsSuccess, listed.Error?.Message);
        Assert.Equal(record.Id, Assert.Single(listed.Value!).Id);
        Assert.True(loaded.IsSuccess, loaded.Error?.Message);
        Assert.Equal(record.AgentProfileName, loaded.Value!.AgentProfileName);
        Assert.Equal(capabilities, loaded.Value.Capabilities);
    }

    [Fact]
    public async Task FinishOrder_WhenChatLifecycleGuardRejects_KeepsOrderAndBenchActive()
    {
        var orderNumber = await CreateAsync("Chat blocks finish");
        var started = await _start.ExecuteAsync(new StartOrderRequest(orderNumber, "main"));
        Assert.True(started.IsSuccess, started.Error?.Message);
        _chatLifecycle.Error = new KitchenError(
            KitchenErrorCode.ChatLifecycleBlocked,
            "Session #1 is still working.",
            null,
            "Stop or resolve the session before finishing this order.",
            null);

        var result = await _finish.ExecuteAsync(new FinishOrderRequest(orderNumber, FinishDisposition.Served));

        Assert.False(result.IsSuccess);
        Assert.Equal(KitchenErrorCode.ChatLifecycleBlocked, result.Error!.Code);
        var order = await DetailsAsync(orderNumber);
        Assert.Equal(OrderStatus.Active, order.Status);
        Assert.Equal(BenchState.Occupied, order.Bench!.State);
    }

    [Fact]
    public async Task FinishOrder_WhenTerminalShutdownFails_SkipsSafetyCheckAndKeepsBenchAssigned()
    {
        var started = await StartAsync("Terminal shutdown failure");
        var statusCheckCount = _git.WorktreeStatusCalls;
        _terminalLifecycle.Error = new KitchenError(
            KitchenErrorCode.TerminalShutdownFailed,
            "The terminal process could not be confirmed stopped.",
            null,
            "Retry after checking the terminal process.",
            null);

        var result = await _finish.ExecuteAsync(
            new FinishOrderRequest(started.Number, FinishDisposition.Served));

        Assert.False(result.IsSuccess);
        Assert.Equal(KitchenErrorCode.TerminalShutdownFailed, result.Error!.Code);
        Assert.Equal(statusCheckCount, _git.WorktreeStatusCalls);
        var order = await DetailsAsync(started.Number);
        Assert.Equal(OrderStatus.Active, order.Status);
        Assert.Equal(BenchState.Occupied, order.Bench!.State);
        Assert.Equal(started.Number, Assert.Single(_terminalLifecycle.OrdersStopped));
        Assert.Equal(OperationState.Failed, (await ListOperationsAsync()).Last().State);
    }

    [Fact]
    public async Task StartOrder_WhenWorktreeAddFails_ReleasesBenchAndKeepsOrderPlanned()
    {
        _git.FailWorktreeAdd = true;
        var created = await CreateAsync("Failing start");

        var started = await _start.ExecuteAsync(new StartOrderRequest(created, "main"));

        Assert.False(started.IsSuccess);
        Assert.Equal(KitchenErrorCode.OperationFailed, started.Error!.Code);
        var order = await DetailsAsync(created);
        Assert.Equal(OrderStatus.Planned, order.Status);
        var benches = await ListBenchesAsync();
        Assert.Equal(BenchState.Available, Assert.Single(benches).State);
    }

    [Fact]
    public async Task StartOrder_WhenSetupScriptFails_ReleasesBenchAndJournalRecordsFailure()
    {
        var created = await CreateAsync("Setup failure");
        await using (var uow = await _factory.BeginAsync(false, CancellationToken.None))
        {
            var setup = await uow.Kitchen.GetSetupAsync(CancellationToken.None);
            setup!.Apply(new SaveKitchenSetupRequest("main", "echo setup", 15, 20, null), DateTimeOffset.UtcNow);
            await uow.Kitchen.SaveSetupAsync(setup, CancellationToken.None);
            await uow.CommitAsync(CancellationToken.None);
        }

        _start = RebuildStartWithShell(new FakeShellRunner { ExitCode = 1 });

        var started = await _start.ExecuteAsync(new StartOrderRequest(created, "main"));

        Assert.False(started.IsSuccess);
        Assert.Equal(OperationState.Failed, Assert.Single(await ListOperationsAsync()).State);
        Assert.Equal(OrderStatus.Planned, (await DetailsAsync(created)).Status);
        Assert.Equal(BenchState.Available, Assert.Single(await ListBenchesAsync()).State);
    }

    [Fact]
    public async Task FinishOrder_DirtyBench_IsRefused()
    {
        var started = await StartAsync("Dirty finish");
        _git.Statuses[started.Bench!.Path] = DirtyStatus(started.Bench.Path, started.BranchName!);

        var finished = await _finish.ExecuteAsync(new FinishOrderRequest(started.Number, FinishDisposition.Served));

        Assert.False(finished.IsSuccess);
        Assert.Equal(KitchenErrorCode.BenchNotClean, finished.Error!.Code);
        Assert.Equal(OrderStatus.Active, (await DetailsAsync(started.Number)).Status);
    }

    [Fact]
    public async Task StartOrder_MissingBaseRef_KeepsOrderPlanned()
    {
        var created = await CreateAsync("Missing base");

        var started = await _start.ExecuteAsync(new StartOrderRequest(created, "missing"));

        Assert.False(started.IsSuccess);
        Assert.Equal(KitchenErrorCode.BaseRefNotFound, started.Error!.Code);
        Assert.Equal(OrderStatus.Planned, (await DetailsAsync(created)).Status);
        Assert.Empty(await ListBenchesAsync());
    }

    [Fact]
    public async Task FinishOrder_RebaseInProgress_IsRefused()
    {
        var started = await StartAsync("Rebase in progress");
        var path = started.Bench!.Path;
        _git.Statuses[path] = new WorktreeStatus(started.BranchName, false, true, "rebase", string.Empty);

        var finished = await _finish.ExecuteAsync(new FinishOrderRequest(started.Number, FinishDisposition.Served));

        Assert.False(finished.IsSuccess);
        Assert.Equal(KitchenErrorCode.GitOperationInProgress, finished.Error!.Code);
        Assert.Equal(OrderStatus.Active, (await DetailsAsync(started.Number)).Status);
    }

    [Fact]
    public async Task FinishOrder_WrongBranchCheckedOut_IsRefused()
    {
        var started = await StartAsync("Wrong branch finish");
        _git.SetBranch(started.Bench!.Path, "other");

        var finished = await _finish.ExecuteAsync(new FinishOrderRequest(started.Number, FinishDisposition.Served));

        Assert.False(finished.IsSuccess);
        Assert.Equal(KitchenErrorCode.WrongBranchCheckedOut, finished.Error!.Code);
    }

    [Fact]
    public async Task RemoveBench_DeletesRegistrationAndWorktree()
    {
        var started = await StartAsync("Removable");
        await _finish.ExecuteAsync(new FinishOrderRequest(started.Number, FinishDisposition.Served));

        var removed = await _remove.ExecuteAsync(new BenchRemovalRequest(started.Bench!.Number, false));

        Assert.True(removed.IsSuccess, removed.Error?.Message);
        Assert.Empty(await ListBenchesAsync());
        Assert.False(Directory.Exists(started.Bench.Path));
    }

    [Fact]
    public async Task ReleaseOwnership_DeletesRegistrationAndKeepsDirectory()
    {
        var started = await StartAsync("Releasable");
        await _finish.ExecuteAsync(new FinishOrderRequest(started.Number, FinishDisposition.Served));

        var released = await _release.ExecuteAsync(started.Bench!.Number, CancellationToken.None);

        Assert.True(released.IsSuccess, released.Error?.Message);
        Assert.Empty(await ListBenchesAsync());
        Assert.True(Directory.Exists(started.Bench.Path));
    }

    private StartOrderHandler RebuildStartWithShell(IShellRunner shell)
    {
        var layout = new TestPathLayout(_root);
        var context = new KitchenContext(
            1,
            "repo",
            _root,
            Path.Combine(_root, ".git"),
            Path.Combine(_root, "kitchen.db"),
            layout.DefaultBenchRoot(1),
            layout.LogRoot(1),
            new FakeLease());
        var fileSystem = new CodeKitchen.Platform.FileSystem();
        var clock = new SystemClock();
        var journal = new OperationJournal(new MemoryLogStore(), layout, context, _events, clock);
        return new StartOrderHandler(
            _factory,
            _git,
            _git,
            _git,
            journal,
            _events,
            clock,
            layout,
            fileSystem,
            shell,
            new BaseRefResolver(_git, _git),
            new BenchSafetyChecker(_git, layout, fileSystem, context),
            new SemaphoreGitMutationGate(),
            context);
    }

    private async Task<long> CreateAsync(string title)
    {
        var created = await _create.ExecuteAsync(new CreateOrderRequest(title), CancellationToken.None);
        Assert.True(created.IsSuccess, created.Error?.Message);
        return created.Value!.Number;
    }

    private async Task<OrderDetail> StartAsync(string title)
    {
        var number = await CreateAsync(title);
        var started = await _start.ExecuteAsync(new StartOrderRequest(number, "main"));
        Assert.True(started.IsSuccess, started.Error?.Message);
        return started.Value!;
    }

    private async Task<OrderDetail> DetailsAsync(long number)
    {
        await using var uow = await _factory.BeginAsync(true, CancellationToken.None);
        var order = await uow.Orders.GetAsync(number, CancellationToken.None);
        var bench = await uow.Benches.GetByOrderAsync(number, CancellationToken.None);
        return CodeKitchen.Application.Mapping.OrderMapping.ToDetail(order!, bench);
    }

    private async Task<IReadOnlyList<CodeKitchen.Application.Domain.Benches.Bench>> ListBenchesAsync()
    {
        await using var uow = await _factory.BeginAsync(true, CancellationToken.None);
        return await uow.Benches.ListAsync(CancellationToken.None);
    }

    private async Task<IReadOnlyList<OperationRecord>> ListOperationsAsync()
    {
        await using var uow = await _factory.BeginAsync(true, CancellationToken.None);
        var running = new List<OperationRecord>();
        await using var connection = SqliteConnectionFactory.Open(Path.Combine(_root, "kitchen.db"));
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, kind, order_id, bench_id, state, started_at, finished_at, log_path, log_tail, error_code, error_message, recovery_json FROM operations ORDER BY id;";
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            running.Add(OperationRecord.Rehydrate(
                reader.GetInt64(0),
                Enum.Parse<OperationKind>(reader.GetString(1)),
                reader.IsDBNull(2) ? null : reader.GetInt64(2),
                reader.IsDBNull(3) ? null : reader.GetInt64(3),
                Enum.Parse<OperationState>(reader.GetString(4)),
                DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(5)),
                reader.IsDBNull(6) ? null : DateTimeOffset.FromUnixTimeMilliseconds(reader.GetInt64(6)),
                reader.GetString(7),
                reader.IsDBNull(8) ? null : reader.GetString(8),
                reader.IsDBNull(9) ? null : reader.GetString(9),
                reader.IsDBNull(10) ? null : reader.GetString(10),
                reader.IsDBNull(11) ? null : reader.GetString(11)));
        }

        return running;
    }

    private static WorktreeStatus DirtyStatus(string path, string branch) =>
        new(branch, false, false, null, " M dirty.txt");

    public Task DisposeAsync()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch
        {
        }

        return Task.CompletedTask;
    }

    private sealed class TestPathLayout(string home) : IKitchenPathLayout
    {
        public string HomeDirectory => home;
        public string GlobalDatabasePath => Path.Combine(home, "global.db");
        public string KitchenDirectory(long kitchenId) => Path.Combine(home, "kitchens", kitchenId.ToString());
        public string KitchenDatabasePath(long kitchenId) => Path.Combine(KitchenDirectory(kitchenId), "kitchen.db");
        public string LockPath(long kitchenId) => Path.Combine(KitchenDirectory(kitchenId), ".lock");
        public string ActivationEndpointPath(long kitchenId) => Path.Combine(KitchenDirectory(kitchenId), "instance.sock");
        public string LogRoot(long kitchenId) => Path.Combine(KitchenDirectory(kitchenId), "logs");
        public string OperationLogPath(long kitchenId, long operationId) => Path.Combine(LogRoot(kitchenId), "operations", $"{operationId}.log");
        public string DefaultBenchRoot(long kitchenId) => Path.Combine(home, "benches", kitchenId.ToString());
        public string BenchRoot(long kitchenId, string? benchRootOverride) => Path.Combine(benchRootOverride ?? DefaultBenchRoot(kitchenId), kitchenId.ToString());
        public string BenchPath(long kitchenId, long benchNumber, string? benchRootOverride) => Path.Combine(BenchRoot(kitchenId, benchRootOverride), $"bench-{benchNumber:D3}");
    }

    private sealed class FakeGit(IFileSystem fileSystem) : IGitProbe, IGitBranches, IGitWorktrees
    {
        private readonly Dictionary<string, WorktreeInfo> _worktrees = new(StringComparer.Ordinal);

        public bool FailWorktreeAdd { get; set; }

        public Dictionary<string, WorktreeStatus> Statuses { get; } = new(StringComparer.Ordinal);

        public int WorktreeStatusCalls { get; private set; }

        public void SetBranch(string path, string? branch) =>
            _worktrees[path] = _worktrees[path] with { Branch = branch };

        public Task<Result<RepositoryIdentity>> ResolveAsync(string folder, CancellationToken ct) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<WorktreeInfo>> ListWorktreesAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<WorktreeInfo>>(_worktrees.Values.ToList());

        public Task<bool> LocalBranchExistsAsync(string branch, CancellationToken ct) =>
            Task.FromResult(branch == "main");

        public Task<bool> RemoteTrackingRefExistsAsync(string remoteRef, CancellationToken ct) =>
            Task.FromResult(false);

        public Task<IReadOnlyList<string>> ListRemotesAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<string>>([]);

        public Task<IReadOnlyList<string>> ListLocalBranchesAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<string>>(["main"]);

        public Task<IReadOnlyList<RemoteRef>> ListRemoteTrackingBranchesAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<RemoteRef>>([]);

        public Task<string?> GetSuggestedDefaultRefAsync(CancellationToken ct) =>
            Task.FromResult<string?>("main");

        public Task<string?> GetRevisionAsync(string revision, CancellationToken ct) =>
            Task.FromResult<string?>("base");

        public Task<string?> GetWorktreeRevisionAsync(string worktreePath, string revision, CancellationToken ct) =>
            Task.FromResult<string?>("base");

        public Task<WorktreeStatus> GetWorktreeStatusAsync(string path, CancellationToken ct)
        {
            WorktreeStatusCalls++;
            return Task.FromResult(Statuses.TryGetValue(path, out var status)
                ? status
                : new WorktreeStatus(
                    _worktrees.TryGetValue(path, out var info) ? info.Branch : null,
                    false,
                    true,
                    null,
                    string.Empty));
        }

        public Task<GitResult> FetchAsync(string remote, string branch) =>
            Task.FromResult(Success());

        public Task<GitResult> CreateInWorktreeAsync(string worktreePath, string branch, string baseRef) =>
            Task.FromResult(Add(worktreePath, branch));

        public Task<GitResult> CheckoutAsync(string worktreePath, string branch)
        {
            SetBranch(worktreePath, branch);
            return Task.FromResult(Success());
        }

        public Task<GitResult> DetachAsync(string worktreePath)
        {
            SetBranch(worktreePath, null);
            return Task.FromResult(Success());
        }

        public Task<GitResult> DeleteAsync(string branch, bool force) =>
            Task.FromResult(Success());

        public Task<GitResult> AddNewAsync(string path, string branch, string baseRef) =>
            Task.FromResult(FailWorktreeAdd ? Failure() : Add(path, branch));

        public Task<GitResult> AddExistingAsync(string path, string branch) =>
            Task.FromResult(FailWorktreeAdd ? Failure() : Add(path, branch));

        public Task<GitResult> RemoveAsync(string path, bool force)
        {
            _worktrees.Remove(path);
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }

            return Task.FromResult(Success());
        }

        public Task<GitResult> PruneAsync() => Task.FromResult(Success());

        public Task<GitResult> DiscardChangesAsync(string path) => Task.FromResult(Success());

        private GitResult Add(string path, string branch)
        {
            fileSystem.CreateDirectory(path);
            _worktrees[path] = new WorktreeInfo(path, "head", branch, false, false);
            return Success();
        }

        private static GitResult Success() => new(0, string.Empty, string.Empty, "git");

        private static GitResult Failure() => new(1, string.Empty, "worktree add failed", "git");
    }

    private sealed class FakeShellRunner : IShellRunner
    {
        public int ExitCode { get; init; }

        public Task<ProcessResult> RunAsync(
            string script,
            string workingDirectory,
            IReadOnlyDictionary<string, string> environmentVariables,
            Action<string>? onStandardOutput,
            Action<string>? onStandardError,
            CancellationToken ct) =>
            Task.FromResult(new ProcessResult(ExitCode, string.Empty, ExitCode == 0 ? string.Empty : "script failed"));
    }

    private sealed class FakeLease : IKitchenInstanceLease
    {
        public long KitchenId => 1;

        public async IAsyncEnumerable<KitchenActivationRequest> ReadActivationRequestsAsync(
            [EnumeratorCancellation] CancellationToken ct)
        {
            await Task.CompletedTask;
            yield break;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class RecordingEvents : IKitchenEventPublisher
    {
        public List<KitchenEvent> Published { get; } = [];

        public void Publish(KitchenEvent evt) => Published.Add(evt);

        public void Complete() { }
    }

    private sealed class MemoryLogStore : IOperationLogStore
    {
        private readonly Dictionary<string, string> _logs = new(StringComparer.Ordinal);

        public Task AppendAsync(string logPath, string line, CancellationToken ct)
        {
            _logs[logPath] = _logs.GetValueOrDefault(logPath) + line + Environment.NewLine;
            return Task.CompletedTask;
        }

        public Task<string?> ReadTailAsync(string logPath, int maxBytes, CancellationToken ct) =>
            Task.FromResult(_logs.GetValueOrDefault(logPath));
    }
    private sealed class TestOrderChatLifecycleGuard : IOrderChatLifecycleGuard
    {
        public KitchenError? Error { get; set; }

        public Task<Result<IAsyncDisposable>> AcquireFinishGuardAsync(
            long orderNumber,
            CancellationToken ct) =>
            Task.FromResult(Error is null
                ? Result<IAsyncDisposable>.Ok(new EmptyGuard())
                : Result<IAsyncDisposable>.Fail(Error));

        private sealed class EmptyGuard : IAsyncDisposable
        {
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }

    private sealed class TestOrderTerminalLifecycleGuard : IOrderTerminalLifecycleGuard
    {
        public KitchenError? Error { get; set; }

        public List<long> OrdersStopped { get; } = [];

        public Task<Result<IAsyncDisposable>> AcquireFinishGuardAsync(
            long orderNumber,
            CancellationToken ct)
        {
            OrdersStopped.Add(orderNumber);
            return Task.FromResult(Error is null
                ? Result<IAsyncDisposable>.Ok(new EmptyGuard())
                : Result<IAsyncDisposable>.Fail(Error));
        }

        private sealed class EmptyGuard : IAsyncDisposable
        {
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }
}
