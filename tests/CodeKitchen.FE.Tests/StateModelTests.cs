using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using CodeKitchen.Contracts.Api;
using CodeKitchen.Contracts.Benches;
using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Events;
using CodeKitchen.Contracts.Git;
using CodeKitchen.Contracts.Kitchens;
using CodeKitchen.Contracts.Operations;
using CodeKitchen.Contracts.Orders;
using CodeKitchen.FE.Features.Chat.Components;
using CodeKitchen.FE.State;
using Xunit;

namespace CodeKitchen.FE.Tests;

public sealed class FakeBoardApi : IOrderBoardApi
{
    public OrderBoard Board { get; set; } = new(
        [new OrderCard(1, "Active task", OrderStatus.Active, "codekitchen/001-active-task", "main",
            new BenchRef(1, "/benches/bench-001", BenchState.Occupied, BenchHealth.Ok),
            new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), null, null, null)],
        [new OrderCard(2, "Planned task", OrderStatus.Planned, null, null, null,
            new DateTimeOffset(2026, 12, 2, 0, 0, 0, TimeSpan.Zero), null, null, null)],
        new KitchenCapacity(2, 1, 15, 20));

    public Func<CancellationToken, Task<Result<OrderBoard>>>? GetHandler { get; set; }

    public int GetCalls { get; private set; }

    public Task<Result<OrderBoard>> GetAsync(CancellationToken ct)
    {
        GetCalls++;
        return GetHandler?.Invoke(ct) ?? Task.FromResult(Result<OrderBoard>.Ok(Board));
    }
}

public sealed class FakeChatApi : IChatApi
{
    private readonly ConcurrentDictionary<string, Channel<ChatEvent>> _sessionEvents = new(StringComparer.Ordinal);
    private readonly Channel<ChatOrderStatusChanged> _orderStatus = Channel.CreateUnbounded<ChatOrderStatusChanged>();

    public Func<long, CancellationToken, Task<Result<IReadOnlyList<ChatSessionSummary>>>>? ListHandler { get; set; }

    public Func<string, CancellationToken, Task<Result<ChatSessionSummary>>>? GetSessionHandler { get; set; }

    public List<long> ListedOrders { get; } = [];

    public List<CreateChatSessionRequest> Preparations { get; } = [];

    public List<(string PreparationId, bool Accepted)> Creations { get; } = [];

    public List<string> CancelledPreparations { get; } = [];

    public List<ChatPromptRequest> Prompts { get; } = [];

    public Func<ChatPromptRequest, CancellationToken, Task<Result>>? PromptHandler { get; set; }

    public List<(string SessionId, ChatPermissionResponse Response)> PermissionResponses { get; } = [];

    public List<(string SessionId, ChatQuestionResponse Response)> QuestionResponses { get; } = [];

    public List<string> OpenedSessions { get; } = [];

    public Func<string, CancellationToken, Task<Result<IReadOnlyList<ChatConfigurationOption>>>>? OpenHandler { get; set; }

    public IReadOnlyList<ChatConfigurationOption> ConfigurationOptions { get; set; } = [];

    public List<(string SessionId, ChatConfigurationSetting Setting)> ConfigurationChanges { get; } = [];

    public Func<string, ChatConfigurationSetting, CancellationToken, Task<Result<IReadOnlyList<ChatConfigurationOption>>>>?
        ConfigurationHandler { get; set; }

    public ChatSessionPreparation Preparation { get; set; } = new(
        "preparation-1",
        new ChatCapabilities(true, true, true, true, false, false, true, false, false, false, false, false),
        null);

    public ChatSessionSummary? CreatedSession { get; set; }

    public CancellationToken SessionSubscriptionToken { get; private set; }

    public ConcurrentDictionary<string, CancellationToken> SessionSubscriptionTokens { get; } =
        new(StringComparer.Ordinal);

    public Task<Result<IReadOnlyList<ChatSessionSummary>>> ListSessionsAsync(long orderNumber, CancellationToken ct)
    {
        ListedOrders.Add(orderNumber);
        return ListHandler?.Invoke(orderNumber, ct)
            ?? Task.FromResult(Result<IReadOnlyList<ChatSessionSummary>>.Ok(Array.Empty<ChatSessionSummary>()));
    }

    public Task<Result<ChatSessionSummary>> GetSessionAsync(string sessionId, CancellationToken ct) =>
        GetSessionHandler?.Invoke(sessionId, ct)
        ?? Task.FromResult(Result<ChatSessionSummary>.Ok(CreatedSession ?? CreateSummary(sessionId, 1)));

    public Task<Result<ChatSessionPreparation>> PrepareSessionAsync(CreateChatSessionRequest request, CancellationToken ct)
    {
        Preparations.Add(request);
        return Task.FromResult(Result<ChatSessionPreparation>.Ok(Preparation));
    }

    public Task<Result<ChatSessionSummary>> CreateSessionAsync(
        string preparationId,
        bool acceptRestoreWarning,
        CancellationToken ct)
    {
        Creations.Add((preparationId, acceptRestoreWarning));
        CreatedSession ??= CreateSummary("session-1", Preparations.LastOrDefault()?.OrderNumber ?? 1);
        return Task.FromResult(Result<ChatSessionSummary>.Ok(CreatedSession));
    }

    public Task<Result> CancelPreparationAsync(string preparationId, CancellationToken ct)
    {
        CancelledPreparations.Add(preparationId);
        return Task.FromResult(Result.Ok());
    }

    public async IAsyncEnumerable<ChatOrderStatusChanged> SubscribeOrderStatusAsync(
        [EnumeratorCancellation] CancellationToken ct)
    {
        await foreach (var update in _orderStatus.Reader.ReadAllAsync(ct))
        {
            yield return update;
        }
    }

    public async IAsyncEnumerable<ChatEvent> SubscribeAsync(
        string sessionId,
        [EnumeratorCancellation] CancellationToken ct)
    {
        SessionSubscriptionToken = ct;
        SessionSubscriptionTokens[sessionId] = ct;
        var channel = _sessionEvents.GetOrAdd(sessionId, static _ => Channel.CreateUnbounded<ChatEvent>());
        await foreach (var chatEvent in channel.Reader.ReadAllAsync(ct))
        {
            yield return chatEvent;
        }
    }

    public Task<Result<IReadOnlyList<ChatConfigurationOption>>> OpenSessionAsync(
        string sessionId,
        CancellationToken ct)
    {
        OpenedSessions.Add(sessionId);
        return OpenHandler?.Invoke(sessionId, ct)
            ?? Task.FromResult(Result<IReadOnlyList<ChatConfigurationOption>>.Ok(ConfigurationOptions));
    }

    public Task<Result> SendPromptAsync(ChatPromptRequest request, CancellationToken ct)
    {
        Prompts.Add(request);
        return PromptHandler?.Invoke(request, ct) ?? Task.FromResult(Result.Ok());
    }

    public Task<Result> CancelTurnAsync(string sessionId, CancellationToken ct) =>
        Task.FromResult(Result.Ok());

    public Task<Result<IReadOnlyList<ChatConfigurationOption>>> SetConfigurationOptionAsync(
        string sessionId,
        ChatConfigurationSetting setting,
        CancellationToken ct)
    {
        ConfigurationChanges.Add((sessionId, setting));
        if (ConfigurationHandler is { } handler)
        {
            return handler(sessionId, setting, ct);
        }

        return Task.FromResult(Result<IReadOnlyList<ChatConfigurationOption>>.Ok(ConfigurationOptions));
    }

    public Task<Result> RespondToPermissionAsync(
        string sessionId,
        ChatPermissionResponse response,
        CancellationToken ct)
    {
        PermissionResponses.Add((sessionId, response));
        return Task.FromResult(Result.Ok());
    }

    public Task<Result> RespondToQuestionAsync(
        string sessionId,
        ChatQuestionResponse response,
        CancellationToken ct)
    {
        QuestionResponses.Add((sessionId, response));
        return Task.FromResult(Result.Ok());
    }

    public void PublishOrderStatus(long orderNumber) =>
        _orderStatus.Writer.TryWrite(new ChatOrderStatusChanged(orderNumber, DateTimeOffset.UtcNow));

    public void PublishSessionEvent(string sessionId, ChatEvent chatEvent)
    {
        var channel = _sessionEvents.GetOrAdd(sessionId, static _ => Channel.CreateUnbounded<ChatEvent>());
        channel.Writer.TryWrite(chatEvent);
    }

    public static ChatSessionSummary CreateSummary(
        string id,
        long orderNumber,
        ChatSessionStatus status = ChatSessionStatus.Idle,
        bool lastTurnCompleted = false,
        ChatCapabilities? capabilities = null) =>
        new(
            id,
            orderNumber,
            "profile-1",
            "Test agent",
            $"external-{id}",
            id,
            status,
            lastTurnCompleted,
            capabilities ?? new ChatCapabilities(true, true, true, true, false, false, true, false, false, false, false, false),
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);
}

public sealed class FakeOrderApi : IOrderApi
{
    public List<CreateOrderRequest> Creates { get; } = [];

    public List<StartOrderRequest> Starts { get; } = [];

    public List<FinishOrderRequest> Finishes { get; } = [];

    public List<long> Discards { get; } = [];

    public Result<OrderDetail>? CreateResult { get; set; }

    public Result<OrderDetail> DetailResult { get; set; } =
        Result<OrderDetail>.Fail(KitchenErrorCode.OrderNotFound, "not found");

    public Result<OrderDetail> StartResult { get; set; } =
        Result<OrderDetail>.Ok(new OrderDetail(1, "Active task", OrderStatus.Active,
            "codekitchen/001-active-task", "main",
            new BenchInfo(1, BenchState.Occupied, BenchHealth.Ok, "/benches/bench-001", 1,
                new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), null, null),
            new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), null, null, null));

    public Func<long, CancellationToken, Task<Result<OrderDetail>>>? GetHandler { get; set; }

    public List<long> Gets { get; } = [];

    public Task<Result<OrderDetail>> GetAsync(long orderNumber, CancellationToken ct)
    {
        Gets.Add(orderNumber);
        return GetHandler?.Invoke(orderNumber, ct) ?? Task.FromResult(DetailResult);
    }

    public Task<Result<OrderDetail>> CreateAsync(CreateOrderRequest request, CancellationToken ct)
    {
        Creates.Add(request);
        return Task.FromResult(CreateResult
            ?? Result<OrderDetail>.Ok(new OrderDetail(3, request.Title, OrderStatus.Planned, null, null, null, DateTimeOffset.UtcNow, null, null, null)));
    }

    public Task<Result<OrderDetail>> StartAsync(StartOrderRequest request)
    {
        Starts.Add(request);
        return Task.FromResult(StartResult);
    }

    public Task<Result<OrderDetail>> FinishAsync(FinishOrderRequest request)
    {
        Finishes.Add(request);
        return Task.FromResult(Result<OrderDetail>.Ok(new OrderDetail(request.OrderNumber, "task", OrderStatus.Served, null, null, null, DateTimeOffset.UtcNow, null, DateTimeOffset.UtcNow, null)));
    }

    public Task<Result<OrderDetail>> AbandonAndDiscardAsync(long orderNumber)
    {
        Discards.Add(orderNumber);
        return Task.FromResult(Result<OrderDetail>.Ok(new OrderDetail(orderNumber, "task", OrderStatus.Abandoned, null, null, null, DateTimeOffset.UtcNow, null, DateTimeOffset.UtcNow, null)));
    }
}

public sealed class FakeRefsApi : IGitRefsApi
{
    public Func<CancellationToken, Task<Result<RefCatalog>>>? GetHandler { get; set; }

    public RefCatalog Catalog { get; set; } = new(["main"], [], "main", "main");

    public Task<Result<RefCatalog>> GetAsync(CancellationToken ct) =>
        GetHandler?.Invoke(ct)
        ?? Task.FromResult(Result<RefCatalog>.Ok(Catalog));
}

public sealed class FakeBenchApi : IBenchApi
{
    private readonly BenchList _benches = new(
        [new BenchInfo(1, BenchState.Available, BenchHealth.Ok, "/benches/bench-001", null,
            DateTimeOffset.UtcNow, null, null)],
        new KitchenCapacity(1, 1, 15, 20));

    public Func<CancellationToken, Task<Result<BenchList>>>? GetHandler { get; set; }

    public Result<BenchRemovalReport> RemoveUnusedResult { get; set; } =
        Result<BenchRemovalReport>.Ok(new BenchRemovalReport([]));

    public Task<Result<BenchList>> GetAsync(CancellationToken ct) =>
        GetHandler?.Invoke(ct) ?? Task.FromResult(Result<BenchList>.Ok(_benches));

    public Task<Result<BenchInfo>> RecheckAsync(long benchNumber, CancellationToken ct) =>
        Task.FromResult(Result<BenchInfo>.Ok(_benches.Benches[0]));

    public List<BenchRemovalRequest> Removals { get; } = [];

    public Task<Result> RemoveAsync(BenchRemovalRequest request)
    {
        Removals.Add(request);
        return Task.FromResult(Result.Ok());
    }

    public Task<Result> ReleaseOwnershipAsync(long benchNumber) => Task.FromResult(Result.Ok());

    public Task<Result<BenchRemovalReport>> RemoveUnusedAsync() =>
        Task.FromResult(RemoveUnusedResult);
}

public sealed class FakeLogbookApi : ILogbookApi
{
    public Func<CancellationToken, Task<Result<Logbook>>>? GetHandler { get; set; }

    public Task<Result<Logbook>> GetAsync(CancellationToken ct) =>
        GetHandler?.Invoke(ct) ?? Task.FromResult(Result<Logbook>.Ok(new Logbook([])));
}

public sealed class FakeWorkspaceApi : IWorkspaceApi
{
    public List<(BenchRef Bench, WorkspaceTarget Target)> OpenedBenches { get; } = [];

    public Result OpenResult { get; set; } = Result.Ok();

    public Task<Result> OpenBenchAsync(BenchRef bench, WorkspaceTarget target)
    {
        OpenedBenches.Add((bench, target));
        return Task.FromResult(OpenResult);
    }

    public Task<Result> OpenKitchenAsync(WorkspaceTarget target) => Task.FromResult(Result.Ok());
}

public sealed class FakeOperationApi : IOperationApi
{
    public Task<Result<OperationInfo>> GetAsync(long operationId, CancellationToken ct) =>
        Task.FromResult(Result<OperationInfo>.Ok(new OperationInfo(operationId, "BenchActivation", "Succeeded", "log", null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow)));
}

public sealed class FakeEvents : IKitchenEvents
{
    public async IAsyncEnumerable<KitchenEvent> ReadAllAsync([EnumeratorCancellation] CancellationToken ct)
    {
        await Task.CompletedTask;
        yield break;
    }
}

public sealed class BlockingEvents : IKitchenEvents
{
    private readonly TaskCompletionSource _started =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    public TaskCompletionSource Started => _started;

    public CancellationToken SubscriptionToken { get; private set; }

    public async IAsyncEnumerable<KitchenEvent> ReadAllAsync(
        [EnumeratorCancellation] CancellationToken ct)
    {
        SubscriptionToken = ct;
        _started.TrySetResult();
        await Task.Delay(Timeout.Infinite, ct);
        yield break;
    }
}

public sealed class TestBed
{
    public FakeBoardApi Board { get; } = new();

    public FakeOrderApi Orders { get; } = new();

    public FakeRefsApi Refs { get; } = new();

    public FakeWorkspaceApi Workspace { get; } = new();

    public FakeChatApi Chat { get; } = new();

    public KitchenShellState Shell { get; } = new();

    public OperationFeedState Feed { get; } = new(new FakeOperationApi(), new FakeEvents());

    public OrderBoardState BoardState { get; }

    public TestBed()
    {
        BoardState = new OrderBoardState(Board, Orders, Refs, Workspace, Chat, Feed);
    }

}

public class OrderBoardStateTests
{
    [Fact]
    public void OrderChatStatus_UsesProductPriorityAndReportsUnavailableSessions()
    {
        var session = FakeChatApi.CreateSummary("idle", 1);
        Assert.Equal(OrderChatActivity.SessionsIdle, OrderChatStatus.FromSessions([session]).Activity);
        Assert.Equal(OrderChatActivity.NoSessions, OrderChatStatus.FromSessions([]).Activity);
        Assert.Equal(
            OrderChatActivity.Completed,
            OrderChatStatus.FromSessions([session with { LastTurnCompleted = true }]).Activity);
        Assert.Equal(
            OrderChatActivity.Working,
            OrderChatStatus.FromSessions([
                session with { LastTurnCompleted = true },
                session with { Status = ChatSessionStatus.Working }
            ]).Activity);
        Assert.Equal(
            OrderChatActivity.NeedsPermission,
            OrderChatStatus.FromSessions([
                session with { Status = ChatSessionStatus.Working },
                session with { Status = ChatSessionStatus.NeedsPermission }
            ]).Activity);
        Assert.Equal(
            OrderChatActivity.NeedsQuestion,
            OrderChatStatus.FromSessions([
                session with { Status = ChatSessionStatus.NeedsPermission },
                session with { Status = ChatSessionStatus.NeedsQuestion }
            ]).Activity);

        var unavailable = OrderChatStatus.FromSessions([
            session with
            {
                Status = ChatSessionStatus.Unavailable,
                Capabilities = session.Capabilities with
                {
                    SessionHistoryReplay = false,
                    SessionResume = false
                }
            }
        ]);
        Assert.True(unavailable.HasUnavailableSession);
        Assert.Contains("cannot be restored", unavailable.Explanation);
    }

    [Fact]
    public async Task ChatStatusRefresh_IsTargetedAndOlderResultsCannotOverwriteNewerResults()
    {
        var firstRefresh = new TaskCompletionSource<Result<IReadOnlyList<ChatSessionSummary>>>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var call = 0;
        var chat = new FakeChatApi
        {
            ListHandler = (_, _) => Interlocked.Increment(ref call) switch
            {
                1 => Task.FromResult(Result<IReadOnlyList<ChatSessionSummary>>.Ok([])),
                2 => firstRefresh.Task,
                _ => Task.FromResult(Result<IReadOnlyList<ChatSessionSummary>>.Ok([
                    FakeChatApi.CreateSummary("permission", 1, ChatSessionStatus.NeedsPermission)
                ]))
            }
        };
        var state = new OrderBoardState(
            new FakeBoardApi(),
            new FakeOrderApi(),
            new FakeRefsApi(),
            new FakeWorkspaceApi(),
            chat,
            new OperationFeedState(new FakeOperationApi(), new FakeEvents()));
        await state.LoadAsync(CancellationToken.None);

        var stale = state.RefreshChatStatusAsync(1, CancellationToken.None);
        await state.RefreshChatStatusAsync(1, CancellationToken.None);
        firstRefresh.SetResult(Result<IReadOnlyList<ChatSessionSummary>>.Ok([
            FakeChatApi.CreateSummary("completed", 1, lastTurnCompleted: true)
        ]));
        await stale;
        await state.RefreshChatStatusAsync(2, CancellationToken.None);

        Assert.Equal(OrderChatActivity.NeedsPermission, state.GetChatStatus(1).Activity);
        Assert.Equal(new long[] { 1, 1, 1 }, chat.ListedOrders);
    }

    [Fact]
    public async Task LoadAsync_ClearsLoadingForFailureCancellationAndExceptionAndRetries()
    {
        var api = new FakeBoardApi
        {
            GetHandler = _ => Task.FromResult(
                Result<OrderBoard>.Fail(
                    KitchenErrorCode.Unexpected,
                    "Temporary failure.",
                    "The service returned an error.",
                    "Retry the load."))
        };
        var state = new OrderBoardState(
            api,
            new FakeOrderApi(),
            new FakeRefsApi(),
            new FakeWorkspaceApi(),
            new FakeChatApi(),
            new OperationFeedState(new FakeOperationApi(), new FakeEvents()));

        await state.LoadAsync(CancellationToken.None);
        Assert.False(state.IsLoading);
        Assert.Equal(
            $"Temporary failure.{Environment.NewLine}The service returned an error.{Environment.NewLine}Retry the load.",
            state.ErrorMessage);

        api.GetHandler = _ => Task.FromResult(Result<OrderBoard>.Ok(api.Board));
        await state.LoadAsync(CancellationToken.None);
        Assert.Equal(2, api.GetCalls);
        Assert.False(state.IsLoading);
        Assert.Null(state.ErrorMessage);

        api.GetHandler = ct => Task.FromCanceled<Result<OrderBoard>>(ct);
        await LoadAssertions.AssertCanceledAsync(state.LoadAsync, () => state.IsLoading);

        api.GetHandler = _ => Task.FromException<Result<OrderBoard>>(new InvalidOperationException("Thrown failure."));
        await state.LoadAsync(CancellationToken.None);
        Assert.False(state.IsLoading);
        Assert.Equal("Thrown failure.", state.ErrorMessage);
    }

    [Fact]
    public async Task LoadAsync_ReportsSetupRequiredWithoutNavigation()
    {
        var api = new FakeBoardApi
        {
            GetHandler = _ => Task.FromResult(
                Result<OrderBoard>.Fail(KitchenErrorCode.SetupRequired, "Kitchen setup is required."))
        };
        var state = new OrderBoardState(
            api,
            new FakeOrderApi(),
            new FakeRefsApi(),
            new FakeWorkspaceApi(),
            new FakeChatApi(),
            new OperationFeedState(new FakeOperationApi(), new FakeEvents()));

        await state.LoadAsync(CancellationToken.None);

        Assert.True(state.SetupRequired);
        Assert.Null(state.ErrorMessage);
        Assert.False(state.IsLoading);
    }

    [Fact]
    public async Task OpenBenchAsync_PassesBenchAndTarget()
    {
        var bed = new TestBed();
        var bench = new BenchRef(2, "/custom/benches/bench-002", BenchState.Occupied, BenchHealth.Ok);

        await bed.BoardState.OpenBenchAsync(bench, WorkspaceTarget.Terminal);

        Assert.Equal((bench, WorkspaceTarget.Terminal), Assert.Single(bed.Workspace.OpenedBenches));
    }

    [Fact]
    public async Task OpenBenchAsync_SurfacesLaunchFailure()
    {
        var bed = new TestBed();
        bed.Workspace.OpenResult = Result.Fail(KitchenErrorCode.Unexpected, "Could not launch terminal.");
        var bench = new BenchRef(2, "/custom/benches/bench-002", BenchState.Occupied, BenchHealth.Ok);

        await bed.BoardState.OpenBenchAsync(bench, WorkspaceTarget.Terminal);

        Assert.Equal("Could not launch terminal.", bed.BoardState.ActionError);
    }

    [Fact]
    public async Task LoadAsync_PopulatesBoardAndCapacity()
    {
        var bed = new TestBed();
        await bed.BoardState.LoadAsync(CancellationToken.None);

        Assert.Single(bed.BoardState.Active);
        Assert.Single(bed.BoardState.Planned);
        Assert.Equal(1, bed.BoardState.Active[0].Number);
        Assert.Equal(2, bed.BoardState.Planned[0].Number);
        Assert.NotNull(bed.BoardState.Capacity);
        Assert.Equal(2, bed.BoardState.Capacity!.OwnedBenches);
        Assert.Equal(1, bed.BoardState.Capacity.AvailableBenches);
        Assert.False(bed.BoardState.IsLoading);
    }

    [Fact]
    public async Task StartAsync_SendsRequestAndReloads()
    {
        var bed = new TestBed();
        await bed.BoardState.LoadAsync(CancellationToken.None);

        await bed.BoardState.StartAsync(new StartOrderRequest(2, "main"));

        var start = Assert.Single(bed.Orders.Starts);
        Assert.Equal(2, start.OrderNumber);
        Assert.Equal("main", start.BaseRef);
        Assert.True(bed.BoardState.IsLoading == false);
    }

    [Fact]
    public async Task StartAsync_SurfacesErrorWhenStartFails()
    {
        var bed = new TestBed();
        bed.Orders.StartResult = Result<OrderDetail>.Fail(
            KitchenErrorCode.BenchLimitReached,
            "The kitchen has reached its maximum.");

        await bed.BoardState.StartAsync(new StartOrderRequest(2, "main"));
        Assert.NotNull(bed.BoardState.ActionError);
        Assert.Contains("maximum", bed.BoardState.ActionError);
    }

    [Fact]
    public async Task AbandonAndDiscardAsync_AbandonsOrderAfterConfirmation()
    {
        var bed = new TestBed();
        var dirtyCard = bed.Board.Board.Active[0] with
        {
            Bench = new BenchRef(1, "/benches/bench-001", BenchState.Occupied, BenchHealth.Dirty)
        };

        Assert.Empty(bed.Orders.Finishes);
        Assert.Empty(bed.Orders.Discards);

        await bed.BoardState.AbandonAndDiscardAsync(dirtyCard.Number);

        Assert.Equal(dirtyCard.Number, Assert.Single(bed.Orders.Discards));
    }

    [Fact]
    public async Task FinishAsync_AbandonsHealthyBenchWithoutDiscard()
    {
        var bed = new TestBed();
        var card = bed.Board.Board.Active[0];

        await bed.BoardState.FinishAsync(card.Number, FinishDisposition.Abandoned);

        Assert.Equal(new FinishOrderRequest(card.Number, FinishDisposition.Abandoned), Assert.Single(bed.Orders.Finishes));
        Assert.Empty(bed.Orders.Discards);
    }

    [Fact]
    public async Task OpenStartDialog_PreparesDefaultRef()
    {
        var bed = new TestBed();
        Assert.True(await bed.BoardState.OpenStartDialogAsync(2));

        Assert.Equal(2, bed.BoardState.StartingOrderNumber);
        Assert.Equal("main", bed.BoardState.StartBaseRef);
    }

    [Fact]
    public async Task OpenStartDialog_ReportsRefCatalogFailure()
    {
        var refs = new FakeRefsApi
        {
            GetHandler = _ => Task.FromResult(
                Result<RefCatalog>.Fail(KitchenErrorCode.Unexpected, "Branches could not be loaded."))
        };
        var state = new OrderBoardState(
            new FakeBoardApi(),
            new FakeOrderApi(),
            refs,
            new FakeWorkspaceApi(),
            new FakeChatApi(),
            new OperationFeedState(new FakeOperationApi(), new FakeEvents()));

        Assert.False(await state.OpenStartDialogAsync(2));
        Assert.Equal("Branches could not be loaded.", state.ActionError);
    }

    [Fact]
    public async Task CreateOrder_SubmitsTrimmedTitle()
    {
        var bed = new TestBed();
        Assert.True(await bed.BoardState.CreateAsync("  Cook something  ", false));
        Assert.Equal("Cook something", Assert.Single(bed.Orders.Creates).Title);
    }

    [Fact]
    public async Task CreateOrder_ShowsApplicationValidationError()
    {
        var bed = new TestBed();
        bed.Orders.CreateResult = Result<OrderDetail>.Fail(
            KitchenErrorCode.InvalidOrderState,
            "Enter an order title.");

        var created = await bed.BoardState.CreateAsync("", false);

        Assert.False(created);
        Assert.Equal("Enter an order title.", bed.BoardState.ActionError);
    }

    [Fact]
    public async Task CreateWithBench_StartFailureReloadsCreatedPlannedOrder()
    {
        var bed = new TestBed();
        bed.Orders.CreateResult = Result<OrderDetail>.Ok(
            new OrderDetail(3, "Cook something", OrderStatus.Planned, null, null, null,
                DateTimeOffset.UtcNow, null, null, null));
        bed.Orders.StartResult = Result<OrderDetail>.Fail(KitchenErrorCode.BenchLimitReached, "No bench available.");

        var started = await bed.BoardState.CreateAsync("Cook something", true);

        Assert.False(started);
        Assert.Equal(1, bed.Board.GetCalls);
        Assert.Contains("No bench available.", bed.BoardState.ActionError);
    }
}

public sealed class OrderChatStateTests
{
    [Fact]
    public void TranscriptMatchesStreamedUserEchoAndBoundsRetainedContent()
    {
        var transcript = new ChatTranscript();
        transcript.AddUserMessage("Inspect the project");

        transcript.AppendMessage(new ChatMessageChunk(
            "session-1",
            DateTimeOffset.UtcNow,
            "agent-echo",
            ChatMessageRole.User,
            "Inspect the project",
            true));

        var echoed = Assert.IsType<ChatTextItem>(Assert.Single(transcript.Items));
        Assert.Equal("agent-echo", echoed.Id);
        Assert.False(echoed.IsPending);

        for (var index = 0; index < 270; index++)
        {
            transcript.AddUserMessage(new string('x', 40_000));
        }

        Assert.Equal(256, transcript.Items.Count);
        Assert.True(transcript.IsTruncated);
        Assert.All(transcript.Items.OfType<ChatTextItem>(), message => Assert.True(message.Text.Length <= 32 * 1024));
    }

    [Fact]
    public void TranscriptIgnoresDuplicateEventsFromARepeatedSubscription()
    {
        var transcript = new ChatTranscript();
        var chunk = new ChatMessageChunk(
            "session-1",
            DateTimeOffset.UtcNow,
            "message-1",
            ChatMessageRole.Agent,
            "The answer",
            false);

        Assert.True(transcript.TryAcceptEvent(chunk));
        transcript.AppendMessage(chunk);
        Assert.False(transcript.TryAcceptEvent(chunk));

        Assert.Equal("The answer", Assert.IsType<ChatTextItem>(Assert.Single(transcript.Items)).Text);
    }

    [Fact]
    public void TranscriptCombinesChunksWithOneMessageIdentity()
    {
        var transcript = new ChatTranscript();
        transcript.AppendMessage(new ChatMessageChunk(
            "session-1",
            DateTimeOffset.UtcNow,
            "message-1",
            ChatMessageRole.Agent,
            "Working ",
            false));
        transcript.AppendMessage(new ChatMessageChunk(
            "session-1",
            DateTimeOffset.UtcNow,
            "message-1",
            ChatMessageRole.Agent,
            "on it.",
            true));

        var message = Assert.IsType<ChatTextItem>(Assert.Single(transcript.Items));
        Assert.Equal("Working on it.", message.Text);
        Assert.False(message.IsPending);
        Assert.True(message.IsComplete);
    }

    [Fact]
    public void TranscriptMergesPartialToolUpdatesAndKeepsContentOnce()
    {
        var transcript = new ChatTranscript();
        var at = DateTimeOffset.UtcNow;
        transcript.UpsertTool(new ChatToolActivity(
            "session-1",
            at,
            "tool-1",
            ChatToolKind.Read,
            "read_file",
            "Reading project files",
            null,
            ChatToolStatus.Started,
            "src/Main.cs"));
        transcript.UpsertTool(new ChatToolActivity(
            "session-1",
            at.AddSeconds(1),
            "tool-1",
            null,
            null,
            null,
            null,
            ChatToolStatus.Completed,
            null));

        var item = Assert.IsType<ChatToolItem>(Assert.Single(transcript.Items));
        Assert.Equal("src/Main.cs", item.Activity.DisplayContent);
        Assert.Equal(ChatToolKind.Read, item.Activity.Kind);
        Assert.Equal("read_file", item.Activity.ToolName);
        Assert.Equal("Reading project files", item.Activity.Title);
        Assert.Equal(ChatToolStatus.Completed, item.Activity.Status);
    }

    [Fact]
    public void MarkdownParserRecognizesCommonStreamingChatFormatting()
    {
        var blocks = ChatMarkdownParser.Parse(
            "# Summary\n\nUse **bold**, *emphasis*, `code`, and [docs](https://example.com).\n\n- item\n1. step\n> quote\n\n```csharp\nvar value = 1;\n```");

        Assert.Equal(6, blocks.Count);
        Assert.Equal(ChatMarkdownBlockKind.Heading, blocks[0].Kind);
        Assert.Equal(1, blocks[0].Level);
        Assert.Contains(blocks[1].Runs, run => run.Style == ChatMarkdownRunStyle.Strong && run.Text == "bold");
        Assert.Contains(blocks[1].Runs, run => run.Style == ChatMarkdownRunStyle.Emphasis && run.Text == "emphasis");
        Assert.Contains(blocks[1].Runs, run => run.Style == ChatMarkdownRunStyle.Code && run.Text == "code");
        Assert.Contains(blocks[1].Runs, run =>
            run.Style == ChatMarkdownRunStyle.Link
            && run.Text == "docs"
            && run.LinkTarget == "https://example.com");
        Assert.Contains(ChatMarkdownParser.ParseInline("snake_case"),
            run => run.Style == ChatMarkdownRunStyle.Plain && run.Text == "snake_case");
        Assert.Equal(ChatMarkdownBlockKind.UnorderedListItem, blocks[2].Kind);
        Assert.Equal(ChatMarkdownBlockKind.OrderedListItem, blocks[3].Kind);
        Assert.Equal(1, blocks[3].Number);
        Assert.Equal(ChatMarkdownBlockKind.Quote, blocks[4].Kind);
        Assert.Equal(ChatMarkdownBlockKind.Code, blocks[5].Kind);
        Assert.Equal("csharp", blocks[5].CodeLanguage);
        Assert.Equal("var value = 1;", blocks[5].CodeText);
    }

    [Fact]
    public void MarkdownParserHandlesTablesTasksNestingStrikethroughImagesAndUnclosedDelimiters()
    {
        var blocks = ChatMarkdownParser.Parse(
            "| Name | Value |\n| --- | --- |\n| alpha | first |\n\n- [ ] todo\n- [x] done\n\n**_nested_** and ~~gone~~ and ![alt text](https://example.com/a.png)\n\n```\nunterminated code");

        var table = Assert.Single(blocks, block => block.Kind == ChatMarkdownBlockKind.Table);
        Assert.Equal(2, table.TableHeader!.Count);
        Assert.Equal("Name", table.TableHeader[0][0].Text);
        Assert.Single(table.TableRows!);
        Assert.Equal("first", table.TableRows![0][1][0].Text);

        var tasks = blocks.Where(block => block.Kind == ChatMarkdownBlockKind.TaskListItem).ToArray();
        Assert.Equal(2, tasks.Length);
        Assert.False(tasks[0].IsChecked);
        Assert.True(tasks[1].IsChecked);
        Assert.Equal("todo", tasks[0].Runs[0].Text);

        var paragraph = Assert.Single(blocks, block => block.Kind == ChatMarkdownBlockKind.Paragraph);
        Assert.Contains(paragraph.Runs, run => run.Style == ChatMarkdownRunStyle.StrongEmphasis && run.Text == "nested");
        Assert.Contains(paragraph.Runs, run => run.Style == ChatMarkdownRunStyle.Strikethrough && run.Text == "gone");
        Assert.Contains(paragraph.Runs, run => run.Style == ChatMarkdownRunStyle.Emphasis && run.Text == "alt text");

        var code = Assert.Single(blocks, block => block.Kind == ChatMarkdownBlockKind.Code);
        Assert.Equal("unterminated code", code.CodeText);

        var streamed = ChatMarkdownParser.ParseInline("still **open");
        Assert.Contains(streamed, run => run.Text == "open" && run.Style == ChatMarkdownRunStyle.Strong);
        Assert.DoesNotContain(streamed, run => run.Text.Contains('*'));
    }

    [Fact]
    public async Task SelectingAnotherSessionCancelsOnlyThePreviousEventSubscription()
    {
        var api = new FakeChatApi
        {
            ListHandler = (_, _) => Task.FromResult(
                Result<IReadOnlyList<ChatSessionSummary>>.Ok([
                    FakeChatApi.CreateSummary("session-1", 42),
                    FakeChatApi.CreateSummary("session-2", 42)
                ]))
        };
        var profiles = new FakeAgentProfilesApi
        {
            Profiles = [new AgentProfile("profile-1", "Test agent", "/agent", [])]
        };
        await using var state = new OrderChatState(api, profiles);
        await state.LoadOrderAsync(42, true, CancellationToken.None);

        await state.SelectSessionAsync("session-1", CancellationToken.None);
        await WaitUntilAsync(() => api.SessionSubscriptionTokens.ContainsKey("session-1"));
        await state.SelectSessionAsync("session-2", CancellationToken.None);
        await WaitUntilAsync(() => api.SessionSubscriptionTokens.ContainsKey("session-2"));

        Assert.True(api.SessionSubscriptionTokens["session-1"].IsCancellationRequested);
        Assert.False(api.SessionSubscriptionTokens["session-2"].IsCancellationRequested);
    }

    [Fact]
    public async Task OpeningAndChangingConfigurationOptionsUpdatesTheSelectedSession()
    {
        var options = new[]
        {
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
        };
        var capabilities = new ChatCapabilities(
            true, true, true, true, false, false, true, false, true, false, false, false);
        var session = FakeChatApi.CreateSummary(
            "configured-session",
            42,
            capabilities: capabilities);
        var configurationRejected = true;
        var api = new FakeChatApi
        {
            ListHandler = (_, _) => Task.FromResult(
                Result<IReadOnlyList<ChatSessionSummary>>.Ok([session])),
            GetSessionHandler = (_, _) => Task.FromResult(Result<ChatSessionSummary>.Ok(session)),
            ConfigurationOptions = options,
            ConfigurationHandler = (_, setting, _) => Task.FromResult(configurationRejected
                ? Result<IReadOnlyList<ChatConfigurationOption>>.Fail(
                    KitchenErrorCode.AgentStartupFailed,
                    "Configuration was rejected.")
                : Result<IReadOnlyList<ChatConfigurationOption>>.Ok(
                    [options[0] with { CurrentValue = setting.Value }]))
        };
        var profiles = new FakeAgentProfilesApi
        {
            Profiles = [new AgentProfile("profile-1", "Test agent", "/agent", [])]
        };
        await using var state = new OrderChatState(api, profiles);
        await state.LoadOrderAsync(42, true, CancellationToken.None);

        await state.SelectSessionAsync(session.Id, CancellationToken.None);

        Assert.Equal("model-1", Assert.Single(state.ConfigurationOptions).CurrentValue);
        Assert.False(await state.SetConfigurationOptionAsync("model", "model-2", CancellationToken.None));
        Assert.Equal("model", state.FailedConfigurationId);
        Assert.NotNull(state.ConfigurationError);
        Assert.Null(state.ApplyingConfigurationId);
        Assert.Equal("model-1", Assert.Single(state.ConfigurationOptions).CurrentValue);

        configurationRejected = false;
        Assert.True(await state.SetConfigurationOptionAsync("model", "model-2", CancellationToken.None));

        Assert.Equal(2, api.ConfigurationChanges.Count);
        var changed = api.ConfigurationChanges[^1];
        Assert.Equal(session.Id, changed.SessionId);
        Assert.Equal(new ChatConfigurationSetting("model", "model-2"), changed.Setting);
        Assert.Equal("model-2", Assert.Single(state.ConfigurationOptions).CurrentValue);
        Assert.Null(state.FailedConfigurationId);
        Assert.Null(state.ConfigurationError);

        var deferredConfiguration =
            new TaskCompletionSource<Result<IReadOnlyList<ChatConfigurationOption>>>(
                TaskCreationOptions.RunContinuationsAsynchronously);
        api.ConfigurationHandler = (_, _, _) => deferredConfiguration.Task;
        var pendingChange = state.SetConfigurationOptionAsync("model", "model-1", CancellationToken.None);
        Assert.Equal("model", state.ApplyingConfigurationId);
        Assert.False(await state.SetConfigurationOptionAsync("model", "model-2", CancellationToken.None));
        deferredConfiguration.SetResult(Result<IReadOnlyList<ChatConfigurationOption>>.Ok(
            [options[0] with { CurrentValue = "model-1" }]));
        Assert.True(await pendingChange);
        Assert.Null(state.ApplyingConfigurationId);
        Assert.Equal("model-1", Assert.Single(state.ConfigurationOptions).CurrentValue);
    }

    [Fact]
    public async Task LoadOrderListsSessionsAndProfilesWithoutStartingAnAgent()
    {
        var api = new FakeChatApi
        {
            ListHandler = (_, _) => Task.FromResult(
                Result<IReadOnlyList<ChatSessionSummary>>.Ok([
                    FakeChatApi.CreateSummary("existing", 42)
                ]))
        };
        var profiles = new FakeAgentProfilesApi
        {
            Profiles = [new AgentProfile("profile-1", "Test agent", "/agent", [])]
        };
        await using var state = new OrderChatState(api, profiles);

        await state.LoadOrderAsync(42, true, CancellationToken.None);

        Assert.Single(state.Sessions);
        Assert.Single(state.Profiles);
        Assert.Equal("profile-1", state.SelectedProfile?.Id);
        Assert.Null(state.SelectedSession);
        Assert.Empty(api.OpenedSessions);
        Assert.Empty(api.Preparations);
    }

    [Fact]
    public async Task CancelledRestoreWarningDisposesPreparationWithoutCreatingSession()
    {
        var api = new FakeChatApi
        {
            Preparation = new ChatSessionPreparation(
                "prepare-warning",
                new ChatCapabilities(false, true, true, true, false, false, true, false, false, false, false, false),
                "Earlier messages cannot be replayed.")
        };
        var profiles = new FakeAgentProfilesApi
        {
            Profiles = [new AgentProfile("profile-1", "Test agent", "/agent", [])]
        };
        await using var state = new OrderChatState(api, profiles);
        await state.LoadOrderAsync(42, true, CancellationToken.None);

        var prepared = await state.PrepareNewSessionAsync(CancellationToken.None);
        Assert.True(prepared.IsSuccess);
        await state.CancelPreparationAsync(CancellationToken.None);

        Assert.Equal("prepare-warning", Assert.Single(api.CancelledPreparations));
        Assert.Empty(api.Creations);
        Assert.Null(state.Preparation);
    }

    [Fact]
    public async Task CreatedSessionStreamsMessagesAndSendsPrompt()
    {
        var api = new FakeChatApi();
        api.ListHandler = (_, _) => Task.FromResult(
            Result<IReadOnlyList<ChatSessionSummary>>.Ok(
                api.CreatedSession is { } created ? [created] : []));
        var profiles = new FakeAgentProfilesApi
        {
            Profiles = [new AgentProfile("profile-1", "Test agent", "/agent", [])]
        };
        await using var state = new OrderChatState(api, profiles);
        await state.LoadOrderAsync(42, true, CancellationToken.None);
        Assert.True((await state.PrepareNewSessionAsync(CancellationToken.None)).IsSuccess);
        Assert.True(await state.CreatePreparedSessionAsync(false, CancellationToken.None));
        Assert.Equal("session-1", state.SelectedSession?.Id);
        Assert.Equal("session-1", Assert.Single(api.OpenedSessions));

        api.PublishSessionEvent("session-1", new ChatMessageChunk(
            "session-1",
            DateTimeOffset.UtcNow,
            "agent-message",
            ChatMessageRole.Agent,
            "Ready.",
            true));
        await WaitUntilAsync(() => state.SelectedTranscript?.Items.Count == 1);

        state.PromptDraft = "  Inspect the failing test  ";
        Assert.True(await state.SendPromptAsync(CancellationToken.None));

        var prompt = Assert.Single(api.Prompts);
        Assert.Equal("Inspect the failing test", prompt.Text);
        Assert.Equal("", state.PromptDraft);
        Assert.Contains(state.SelectedTranscript!.Items.OfType<ChatTextItem>(), message => message.Text == "Inspect the failing test");
    }

    [Fact]
    public async Task CompletingPromptAfterSwitchingSessionsPreservesTheNewSessionDraft()
    {
        var first = FakeChatApi.CreateSummary("first-session", 42);
        var second = FakeChatApi.CreateSummary("second-session", 42);
        var api = new FakeChatApi
        {
            ListHandler = (_, _) => Task.FromResult(
                Result<IReadOnlyList<ChatSessionSummary>>.Ok([first, second]))
        };
        api.GetSessionHandler = (sessionId, _) => Task.FromResult(
            Result<ChatSessionSummary>.Ok(sessionId == first.Id ? first : second));
        var promptCompletion = new TaskCompletionSource<Result>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        api.PromptHandler = (_, _) => promptCompletion.Task;
        var profiles = new FakeAgentProfilesApi
        {
            Profiles = [new AgentProfile("profile-1", "Test agent", "/agent", [])]
        };
        await using var state = new OrderChatState(api, profiles);
        await state.LoadOrderAsync(42, true, CancellationToken.None);
        await state.SelectSessionAsync(first.Id, CancellationToken.None);
        state.PromptDraft = "Prompt for first session";
        var sending = state.SendPromptAsync(CancellationToken.None);
        var firstTranscript = state.SelectedTranscript!;

        await state.SelectSessionAsync(second.Id, CancellationToken.None);
        state.PromptDraft = "Draft for second session";
        promptCompletion.SetResult(Result.Ok());
        Assert.True(await sending);

        Assert.Contains(firstTranscript.Items.OfType<ChatTextItem>(), message => message.Text == "Prompt for first session");
        Assert.Empty(state.SelectedTranscript!.Items);
        Assert.Equal("Draft for second session", state.PromptDraft);
    }

    [Fact]
    public async Task DisposeCancelsOwnedSessionEventSubscription()
    {
        var api = new FakeChatApi();
        var profiles = new FakeAgentProfilesApi
        {
            Profiles = [new AgentProfile("profile-1", "Test agent", "/agent", [])]
        };
        var state = new OrderChatState(api, profiles);
        await state.LoadOrderAsync(42, true, CancellationToken.None);
        Assert.True((await state.PrepareNewSessionAsync(CancellationToken.None)).IsSuccess);
        Assert.True(await state.CreatePreparedSessionAsync(false, CancellationToken.None));
        await WaitUntilAsync(() => api.SessionSubscriptionToken.CanBeCanceled);

        await state.DisposeAsync();

        Assert.True(api.SessionSubscriptionToken.IsCancellationRequested);
    }

    [Fact]
    public async Task StructuredQuestionSelectionsAreSubmittedAndRetainedResolved()
    {
        var capabilities = new ChatCapabilities(
            true, true, true, true, false, false, true, true, false, false, false, false);
        var api = new FakeChatApi
        {
            CreatedSession = FakeChatApi.CreateSummary(
                "question-session",
                42,
                capabilities: capabilities)
        };
        api.ListHandler = (_, _) => Task.FromResult(
            Result<IReadOnlyList<ChatSessionSummary>>.Ok(
                api.CreatedSession is { } created ? [created] : []));
        var profiles = new FakeAgentProfilesApi
        {
            Profiles = [new AgentProfile("profile-1", "Test agent", "/agent", [])]
        };
        await using var state = new OrderChatState(api, profiles);
        await state.LoadOrderAsync(42, true, CancellationToken.None);
        Assert.True((await state.PrepareNewSessionAsync(CancellationToken.None)).IsSuccess);
        Assert.True(await state.CreatePreparedSessionAsync(false, CancellationToken.None));

        var request = new ChatQuestionRequest(
            "question-session",
            DateTimeOffset.UtcNow,
            "question-1",
            "Choose options",
            [
                new ChatQuestionField("features", "Features", ["A", "B"], true),
                new ChatQuestionField("base", "Base", ["main", "develop"], false)
            ]);
        api.PublishSessionEvent("question-session", request);
        await WaitUntilAsync(() => state.SelectedTranscript?.Items.OfType<ChatQuestionItem>().Count() == 1);
        state.ToggleQuestionOption(request, "features", "A");
        state.ToggleQuestionOption(request, "features", "B");
        state.ToggleQuestionOption(request, "features", "A");
        state.ToggleQuestionOption(request, "base", "main");
        state.ToggleQuestionOption(request, "base", "develop");

        await state.RespondToQuestionAsync(request, CancellationToken.None);

        var response = Assert.Single(api.QuestionResponses).Response;
        Assert.Equal(new[] { "B" }, response.Answers["features"]);
        Assert.Equal(new[] { "develop" }, response.Answers["base"]);
        var resolved = Assert.IsType<ChatQuestionItem>(Assert.Single(state.SelectedTranscript!.Items.OfType<ChatQuestionItem>()));
        Assert.Equal(ChatRequestState.Resolved, resolved.State);
        Assert.Equal(new[] { "B" }, resolved.ResolvedAnswers!["features"]);
        Assert.Equal(new[] { "develop" }, resolved.ResolvedAnswers!["base"]);
    }

    [Fact]
    public async Task PermissionResponseIsSentAndRetainedResolved()
    {
        var capabilities = new ChatCapabilities(
            true, true, true, true, false, false, true, false, false, false, false, false);
        var api = new FakeChatApi
        {
            CreatedSession = FakeChatApi.CreateSummary(
                "permission-session",
                42,
                capabilities: capabilities)
        };
        api.ListHandler = (_, _) => Task.FromResult(
            Result<IReadOnlyList<ChatSessionSummary>>.Ok(
                api.CreatedSession is { } created ? [created] : []));
        var profiles = new FakeAgentProfilesApi
        {
            Profiles = [new AgentProfile("profile-1", "Test agent", "/agent", [])]
        };
        await using var state = new OrderChatState(api, profiles);
        await state.LoadOrderAsync(42, true, CancellationToken.None);
        Assert.True((await state.PrepareNewSessionAsync(CancellationToken.None)).IsSuccess);
        Assert.True(await state.CreatePreparedSessionAsync(false, CancellationToken.None));

        var request = new ChatPermissionRequest(
            "permission-session",
            DateTimeOffset.UtcNow,
            "permission-1",
            "Run tests",
            "The agent wants to run the test suite.",
            [new ChatPermissionOption("allow", "Allow")]);
        api.PublishSessionEvent("permission-session", request);
        await WaitUntilAsync(() => state.SelectedTranscript?.Items.OfType<ChatPermissionItem>().Count() == 1);

        await state.RespondToPermissionAsync(request, "allow", CancellationToken.None);

        Assert.Equal(
            ("permission-session", new ChatPermissionResponse("permission-1", "allow")),
            Assert.Single(api.PermissionResponses));
        var resolved = Assert.IsType<ChatPermissionItem>(Assert.Single(state.SelectedTranscript!.Items.OfType<ChatPermissionItem>()));
        Assert.Equal(ChatRequestState.Resolved, resolved.State);
        Assert.Equal("Allow", resolved.ResolvedOptionLabel);
    }

    [Fact]
    public void ChatStatusPrecedenceCoversEveryStatusAndClosedContributesNothing()
    {
        ChatSessionSummary Session(ChatSessionStatus status, bool completed = false) =>
            FakeChatApi.CreateSummary($"s-{status}-{completed}", 42, status, completed);

        Assert.Equal(OrderChatActivity.NeedsQuestion, OrderChatStatus.FromSessions(
            [Session(ChatSessionStatus.NeedsPermission), Session(ChatSessionStatus.NeedsQuestion)]).Activity);
        Assert.Equal(OrderChatActivity.NeedsPermission, OrderChatStatus.FromSessions(
            [Session(ChatSessionStatus.Working), Session(ChatSessionStatus.NeedsPermission)]).Activity);
        Assert.Equal(OrderChatActivity.Working, OrderChatStatus.FromSessions(
            [Session(ChatSessionStatus.Creating), Session(ChatSessionStatus.Working)]).Activity);
        Assert.Equal(OrderChatActivity.Starting, OrderChatStatus.FromSessions(
            [Session(ChatSessionStatus.Failed), Session(ChatSessionStatus.Creating)]).Activity);
        Assert.Equal(OrderChatActivity.Failed, OrderChatStatus.FromSessions(
            [Session(ChatSessionStatus.Interrupted), Session(ChatSessionStatus.Failed)]).Activity);
        Assert.Equal(OrderChatActivity.Interrupted, OrderChatStatus.FromSessions(
            [Session(ChatSessionStatus.Unavailable), Session(ChatSessionStatus.Interrupted)]).Activity);
        Assert.Equal(OrderChatActivity.Unavailable, OrderChatStatus.FromSessions(
            [Session(ChatSessionStatus.Unavailable), Session(ChatSessionStatus.Idle, completed: true)]).Activity);
        Assert.Equal(OrderChatActivity.Completed, OrderChatStatus.FromSessions(
            [Session(ChatSessionStatus.Idle, completed: true)]).Activity);
        Assert.Equal(OrderChatActivity.SessionsIdle, OrderChatStatus.FromSessions(
            [Session(ChatSessionStatus.Closed)]).Activity);
        Assert.Equal(OrderChatActivity.Completed, OrderChatStatus.FromSessions(
            [Session(ChatSessionStatus.Closed, completed: true)]).Activity);
        Assert.True(OrderChatStatus.FromSessions([Session(ChatSessionStatus.Unavailable)]).HasUnavailableSession);
        Assert.True(OrderChatStatus.FromSessions(
            [Session(ChatSessionStatus.Working), Session(ChatSessionStatus.Unavailable)]).HasUnavailableSession);
    }

    [Fact]
    public void TimelineKeepsChronologicalOrderAndResolvedItemsInPlace()
    {
        var transcript = new ChatTranscript();
        var at = DateTimeOffset.UtcNow;
        transcript.AppendMessage(new ChatMessageChunk("s", at, "u1", ChatMessageRole.User, "hi", true));
        transcript.AddTurn(new ChatTurnChanged("s", at.AddSeconds(1), ChatTurnStatus.Started, null));
        transcript.UpsertTool(new ChatToolActivity("s", at.AddSeconds(2), "t1", ChatToolKind.Read, "read", null, null, ChatToolStatus.Started, null));
        transcript.UpsertPermission(new ChatPermissionRequest("s", at.AddSeconds(3), "p1", "Run?", null, [new ChatPermissionOption("allow", "Allow")]));
        transcript.UpsertQuestion(new ChatQuestionRequest("s", at.AddSeconds(4), "q1", "Pick?", [new ChatQuestionField("f", "F", ["A"], false)]));
        transcript.AppendMessage(new ChatMessageChunk("s", at.AddSeconds(5), "a1", ChatMessageRole.Agent, "answer", true));
        transcript.AddTurn(new ChatTurnChanged("s", at.AddSeconds(6), ChatTurnStatus.Completed, null));

        Assert.Equal(
            ["u1", "turn", "tool-t1", "p1", "q1", "a1", "turn"],
            transcript.Items.Select(item => item is ChatTurnItem ? "turn" : item.Id).ToArray());
        Assert.Equal(at.AddSeconds(3), transcript.Items[3].At);

        transcript.ResolvePermission("p1", "Allow");
        Assert.Equal(ChatRequestState.Resolved, transcript.Items.OfType<ChatPermissionItem>().Single().State);
        Assert.Equal("p1", transcript.Items[3].Id);

        transcript.UpsertTool(new ChatToolActivity("s", at.AddSeconds(7), "t1", null, null, null, null, ChatToolStatus.Completed, null));
        Assert.Equal("tool-t1", transcript.Items[2].Id);
        Assert.Equal(7, transcript.Items.Count);
    }

    [Fact]
    public void TruncationFlagIsSetExactlyAfterTheCap()
    {
        var transcript = new ChatTranscript();
        for (var index = 0; index < 256; index++)
        {
            transcript.AddUserMessage($"message {index}");
        }

        Assert.Equal(256, transcript.Items.Count);
        Assert.False(transcript.IsTruncated);

        transcript.AddUserMessage("one too many");
        Assert.Equal(256, transcript.Items.Count);
        Assert.True(transcript.IsTruncated);
    }

    [Fact]
    public async Task DraftsStayPerSessionWhenSwitching()
    {
        var first = FakeChatApi.CreateSummary("draft-first", 42);
        var second = FakeChatApi.CreateSummary("draft-second", 42);
        var api = new FakeChatApi
        {
            ListHandler = (_, _) => Task.FromResult(
                Result<IReadOnlyList<ChatSessionSummary>>.Ok([first, second]))
        };
        api.GetSessionHandler = (sessionId, _) => Task.FromResult(
            Result<ChatSessionSummary>.Ok(sessionId == first.Id ? first : second));
        var profiles = new FakeAgentProfilesApi
        {
            Profiles = [new AgentProfile("profile-1", "Test agent", "/agent", [])]
        };
        await using var state = new OrderChatState(api, profiles);
        await state.LoadOrderAsync(42, true, CancellationToken.None);
        await state.SelectSessionAsync(first.Id, CancellationToken.None);
        state.PromptDraft = "first draft";

        await state.SelectSessionAsync(second.Id, CancellationToken.None);
        Assert.Equal("", state.PromptDraft);
        Assert.Empty(state.SelectedTranscript!.Items);
        state.PromptDraft = "second draft";

        await state.SelectSessionAsync(first.Id, CancellationToken.None);
        Assert.Equal("first draft", state.PromptDraft);

        await state.SelectSessionAsync(second.Id, CancellationToken.None);
        Assert.Equal("second draft", state.PromptDraft);
    }

    [Fact]
    public async Task FailedSendKeepsDraftAndLeavesNoOptimisticMessage()
    {
        var api = new FakeChatApi
        {
            ListHandler = (_, _) => Task.FromResult(
                Result<IReadOnlyList<ChatSessionSummary>>.Ok([FakeChatApi.CreateSummary("send-session", 42)])),
            PromptHandler = (_, _) => Task.FromResult(Result.Fail(KitchenErrorCode.AgentStartupFailed, "Send failed."))
        };
        var profiles = new FakeAgentProfilesApi
        {
            Profiles = [new AgentProfile("profile-1", "Test agent", "/agent", [])]
        };
        await using var state = new OrderChatState(api, profiles);
        await state.LoadOrderAsync(42, true, CancellationToken.None);
        await state.SelectSessionAsync("send-session", CancellationToken.None);
        state.PromptDraft = "keep this draft";

        Assert.False(await state.SendPromptAsync(CancellationToken.None));

        Assert.Equal("keep this draft", state.PromptDraft);
        Assert.NotNull(state.ComposerError);
        Assert.DoesNotContain(state.SelectedTranscript!.Items.OfType<ChatTextItem>(), item => item.Text == "keep this draft");
    }

    [Fact]
    public async Task IncompleteQuestionSubmissionIsRefusedWithoutApiCall()
    {
        var capabilities = new ChatCapabilities(
            true, true, true, true, false, false, true, true, false, false, false, false);
        var api = new FakeChatApi
        {
            CreatedSession = FakeChatApi.CreateSummary("validation-session", 42, capabilities: capabilities)
        };
        api.ListHandler = (_, _) => Task.FromResult(
            Result<IReadOnlyList<ChatSessionSummary>>.Ok(
                api.CreatedSession is { } created ? [created] : []));
        var profiles = new FakeAgentProfilesApi
        {
            Profiles = [new AgentProfile("profile-1", "Test agent", "/agent", [])]
        };
        await using var state = new OrderChatState(api, profiles);
        await state.LoadOrderAsync(42, true, CancellationToken.None);
        Assert.True((await state.PrepareNewSessionAsync(CancellationToken.None)).IsSuccess);
        Assert.True(await state.CreatePreparedSessionAsync(false, CancellationToken.None));

        var request = new ChatQuestionRequest(
            "validation-session",
            DateTimeOffset.UtcNow,
            "question-validation",
            "Choose options",
            [
                new ChatQuestionField("features", "Features", ["A", "B"], true),
                new ChatQuestionField("base", "Base", ["main"], false)
            ]);
        api.PublishSessionEvent("validation-session", request);
        await WaitUntilAsync(() => state.SelectedTranscript?.Items.OfType<ChatQuestionItem>().Count() == 1);
        state.ToggleQuestionOption(request, "features", "A");

        await state.RespondToQuestionAsync(request, CancellationToken.None);

        Assert.Empty(api.QuestionResponses);
        var item = Assert.Single(state.SelectedTranscript!.Items.OfType<ChatQuestionItem>());
        Assert.Equal(ChatRequestState.Pending, item.State);
        Assert.Equal("Answer every question to continue.", item.ErrorText);
    }

    [Fact]
    public void ComposerReasonDerivationCoversEveryStatus()
    {
        Assert.Equal(ChatComposerDisabledReason.Enabled,
            ChatComposerPresentation.ComposerReason(ChatSessionStatus.Idle, true, false));
        Assert.Equal(ChatComposerDisabledReason.FailedRetry,
            ChatComposerPresentation.ComposerReason(ChatSessionStatus.Failed, true, false));
        Assert.True(ChatComposerPresentation.IsComposerEnabled(ChatComposerDisabledReason.FailedRetry));
        Assert.Equal(ChatComposerDisabledReason.Starting,
            ChatComposerPresentation.ComposerReason(ChatSessionStatus.Creating, true, false));
        Assert.Equal(ChatComposerDisabledReason.Working,
            ChatComposerPresentation.ComposerReason(ChatSessionStatus.Working, true, false));
        Assert.Equal(ChatComposerDisabledReason.PermissionNeeded,
            ChatComposerPresentation.ComposerReason(ChatSessionStatus.NeedsPermission, true, false));
        Assert.Equal(ChatComposerDisabledReason.QuestionNeeded,
            ChatComposerPresentation.ComposerReason(ChatSessionStatus.NeedsQuestion, true, false));
        Assert.Equal(ChatComposerDisabledReason.Interrupted,
            ChatComposerPresentation.ComposerReason(ChatSessionStatus.Interrupted, true, false));
        Assert.Equal(ChatComposerDisabledReason.Unavailable,
            ChatComposerPresentation.ComposerReason(ChatSessionStatus.Unavailable, true, false));
        Assert.Equal(ChatComposerDisabledReason.Closed,
            ChatComposerPresentation.ComposerReason(ChatSessionStatus.Closed, true, false));
        Assert.Equal(ChatComposerDisabledReason.ReadOnlyFinished,
            ChatComposerPresentation.ComposerReason(ChatSessionStatus.Idle, false, false));
        Assert.Equal(ChatComposerDisabledReason.Sending,
            ChatComposerPresentation.ComposerReason(ChatSessionStatus.Idle, true, isSending: true));
        Assert.Equal(ChatComposerDisabledReason.NoSession,
            ChatComposerPresentation.ComposerReason(null, true, false));

        var capable = FakeChatApi.CreateSummary("capable", 42).Capabilities;
        Assert.Equal(ChatStopPresentation.Available,
            ChatComposerPresentation.StopPresentation(capable, ChatSessionStatus.Working));
        Assert.Equal(ChatStopPresentation.Available,
            ChatComposerPresentation.StopPresentation(capable, ChatSessionStatus.NeedsPermission));
        Assert.Equal(ChatStopPresentation.UnavailableDuringQuestion,
            ChatComposerPresentation.StopPresentation(capable, ChatSessionStatus.NeedsQuestion));
        Assert.Equal(ChatStopPresentation.Hidden,
            ChatComposerPresentation.StopPresentation(capable, ChatSessionStatus.Idle));
    }

    [Fact]
    public async Task ReopenFailureKeepsLastTranscriptAndRetryReopens()
    {
        var session = FakeChatApi.CreateSummary("retry-session", 42);
        var api = new FakeChatApi
        {
            ListHandler = (_, _) => Task.FromResult(
                Result<IReadOnlyList<ChatSessionSummary>>.Ok([session]))
        };
        api.GetSessionHandler = (_, _) => Task.FromResult(Result<ChatSessionSummary>.Ok(session));
        var profiles = new FakeAgentProfilesApi
        {
            Profiles = [new AgentProfile("profile-1", "Test agent", "/agent", [])]
        };
        await using var state = new OrderChatState(api, profiles);
        await state.LoadOrderAsync(42, true, CancellationToken.None);
        await state.SelectSessionAsync(session.Id, CancellationToken.None);
        api.PublishSessionEvent(session.Id, new ChatMessageChunk(
            session.Id, DateTimeOffset.UtcNow, "kept-1", ChatMessageRole.Agent, "Kept.", true));
        await WaitUntilAsync(() => state.SelectedTranscript?.Items.Count == 1);

        api.OpenHandler = (_, _) => Task.FromResult(
            Result<IReadOnlyList<ChatConfigurationOption>>.Fail(KitchenErrorCode.AgentStartupFailed, "Open failed."));
        api.PublishSessionEvent(session.Id, new ChatSessionChanged(
            session.Id, DateTimeOffset.UtcNow, null, null, ChatSessionStatus.Interrupted, null));
        await WaitUntilAsync(() => state.SelectedSession?.Status == ChatSessionStatus.Interrupted);
        await state.SelectSessionAsync(session.Id, CancellationToken.None);

        Assert.NotNull(state.ErrorMessage);
        Assert.Contains(state.SelectedTranscript!.Items.OfType<ChatTextItem>(), item => item.Text == "Kept.");

        api.OpenHandler = null;
        await state.SelectSessionAsync(session.Id, CancellationToken.None);
        Assert.Null(state.ErrorMessage);
        Assert.Contains(state.SelectedTranscript!.Items.OfType<ChatTextItem>(), item => item.Text == "Kept.");
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (!condition())
        {
            await Task.Delay(10, timeout.Token);
        }
    }
}

public class KitchenShellStateTests
{
    [Fact]
    public void SetRoute_StoresPageAndSelectedOrder()
    {
        var shell = new KitchenShellState();
        Assert.Equal(KitchenPage.Picker, shell.CurrentPage);

        shell.SetRoute(KitchenPage.Board, null);
        Assert.Equal(KitchenPage.Board, shell.CurrentPage);
        Assert.Equal(KitchenPage.Picker, shell.PreviousPage);

        shell.SetRoute(KitchenPage.Order, 42);
        Assert.Equal(KitchenPage.Order, shell.CurrentPage);
        Assert.Equal(42, shell.SelectedOrderNumber);

        shell.SetRoute(KitchenPage.Board, null);
        Assert.Equal(KitchenPage.Board, shell.CurrentPage);
        Assert.Null(shell.SelectedOrderNumber);
    }

    [Fact]
    public void SetKitchen_StoresKitchenName()
    {
        var shell = new KitchenShellState();
        shell.SetKitchen("Repo");
        Assert.Equal("Repo", shell.KitchenName);
    }
}

public class OperationFeedStateTests
{
    [Fact]
    public async Task RunAsync_RemainsActiveAcrossRouteChanges()
    {
        var operationResult = new TaskCompletionSource<Result>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var feed = new OperationFeedState(new FakeOperationApi(), new FakeEvents());

        var running = feed.RunAsync("Starting order #042", () => operationResult.Task);

        Assert.True(feed.IsRunning);
        Assert.Equal("Starting order #042", feed.CurrentLabel);
        var shell = new KitchenShellState();
        shell.SetRoute(KitchenPage.Board, null);
        shell.SetRoute(KitchenPage.Logbook, null);
        Assert.True(feed.IsRunning);

        operationResult.SetResult(Result.Ok());
        Assert.True(await running);
        Assert.False(feed.IsRunning);
        Assert.Null(feed.CurrentLabel);
    }

    [Fact]
    public async Task StopEventsAsync_CancelsEventSubscription()
    {
        var events = new BlockingEvents();
        var feed = new OperationFeedState(new FakeOperationApi(), events);
        feed.StartEvents();
        await events.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        await feed.StopEventsAsync();

        Assert.True(events.SubscriptionToken.IsCancellationRequested);
    }
}

public class ToastsStateTests
{
    [Fact]
    public async Task Clear_CancelsCurrentNotice()
    {
        await using var toasts = new ToastsState();

        toasts.Add("Order created.");
        Assert.Equal("Order created.", toasts.LatestMessage);

        toasts.Clear();
        Assert.Null(toasts.LatestMessage);
    }
}

public class OrderDetailsStateTests
{
    [Fact]
    public async Task LoadAsync_SameOrderFailureRetainsLastSuccessfulDetail()
    {
        var orders = new FakeOrderApi
        {
            GetHandler = (_, _) => Task.FromResult(
                Result<OrderDetail>.Ok(StateTestHelpers.CreateOrderDetail(42)))
        };
        var state = new OrderDetailsState(
            orders,
            new OperationFeedState(new FakeOperationApi(), new FakeEvents()));

        await state.LoadAsync(42, CancellationToken.None);
        orders.GetHandler = (_, _) => Task.FromResult(
            Result<OrderDetail>.Fail(KitchenErrorCode.Unexpected, "Refresh failed."));
        await state.LoadAsync(42, CancellationToken.None);

        Assert.Equal(42, state.Detail?.Number);
        Assert.Equal("Refresh failed.", state.ErrorMessage);
    }

    [Fact]
    public async Task LoadAsync_SecondFailureClearsPreviousOrder()
    {
        var orders = new FakeOrderApi
        {
            GetHandler = (number, _) => Task.FromResult(number == 1
                ? Result<OrderDetail>.Ok(StateTestHelpers.CreateOrderDetail(1))
                : Result<OrderDetail>.Fail(KitchenErrorCode.OrderNotFound, "Order not found."))
        };
        var state = new OrderDetailsState(
            orders,
            new OperationFeedState(new FakeOperationApi(), new FakeEvents()));

        await state.LoadAsync(1, CancellationToken.None);
        Assert.Equal(1, state.Detail?.Number);

        await state.LoadAsync(2, CancellationToken.None);

        Assert.Null(state.Detail);
        Assert.Equal("Order not found.", state.ErrorMessage);
        Assert.False(state.IsLoading);
    }

    [Fact]
    public async Task LoadAsync_SupersededRequestCannotReplaceCurrentOrder()
    {
        var firstRequest = new TaskCompletionSource<Result<OrderDetail>>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var orders = new FakeOrderApi
        {
            GetHandler = (number, _) => number == 1
                ? firstRequest.Task
                : Task.FromResult(Result<OrderDetail>.Ok(StateTestHelpers.CreateOrderDetail(number)))
        };
        var state = new OrderDetailsState(
            orders,
            new OperationFeedState(new FakeOperationApi(), new FakeEvents()));

        var firstLoad = state.LoadAsync(1, CancellationToken.None);
        await state.LoadAsync(2, CancellationToken.None);
        firstRequest.SetResult(Result<OrderDetail>.Ok(StateTestHelpers.CreateOrderDetail(1)));
        await firstLoad;

        Assert.Equal(2, state.Detail?.Number);
        Assert.False(state.IsLoading);
    }

    [Fact]
    public async Task LoadAsync_ClearsLoadingForCancellationAndException()
    {
        var orders = new FakeOrderApi();
        var state = new OrderDetailsState(
            orders,
            new OperationFeedState(new FakeOperationApi(), new FakeEvents()));
        orders.GetHandler = (_, ct) => Task.FromCanceled<Result<OrderDetail>>(ct);

        await LoadAssertions.AssertCanceledAsync(
            ct => state.LoadAsync(42, ct),
            () => state.IsLoading);

        orders.GetHandler = (_, _) =>
            Task.FromException<Result<OrderDetail>>(new InvalidOperationException("Thrown failure."));
        await state.LoadAsync(42, CancellationToken.None);

        Assert.False(state.IsLoading);
        Assert.Equal("Thrown failure.", state.ErrorMessage);
    }

    [Fact]
    public async Task AbandonAndDiscardAsync_AbandonsOrder()
    {
        var orderNumber = 42;
        var orders = new FakeOrderApi
        {
            DetailResult = Result<OrderDetail>.Ok(new OrderDetail(
                orderNumber,
                "Smoke test",
                OrderStatus.Active,
                "codekitchen/042-smoke-test",
                "main",
                new BenchInfo(
                    1,
                    BenchState.Occupied,
                    BenchHealth.Ok,
                    "/benches/bench-001",
                    orderNumber,
                    DateTimeOffset.UtcNow,
                    null,
                    "The bench has uncommitted changes."),
                DateTimeOffset.UtcNow,
                null,
                null,
                null))
        };
        var state = new OrderDetailsState(
            orders,
            new OperationFeedState(new FakeOperationApi(), new FakeEvents()));

        await state.LoadAsync(orderNumber, CancellationToken.None);
        Assert.True(await state.AbandonAndDiscardAsync());

        Assert.Equal(orderNumber, Assert.Single(orders.Discards));
    }
}

public class BenchAndLogbookStateTests
{
    [Fact]
    public async Task RemoveWithConfirmation_CancelDoesNotCallApi()
    {
        var api = new FakeBenchApi();
        var state = new BenchesState(
            api,
            new FakeWorkspaceApi(),
            new OperationFeedState(new FakeOperationApi(), new FakeEvents()));
        var bench = new BenchInfo(1, BenchState.Available, BenchHealth.Dirty, "/benches/bench-001", null,
            DateTimeOffset.UtcNow, null, "Dirty.");

        var removed = await state.RemoveWithConfirmationAsync(bench, _ => Task.FromResult(false));

        Assert.False(removed);
        Assert.Empty(api.Removals);
    }

    [Fact]
    public async Task RemoveWithConfirmation_ConfirmSendsForceForUnhealthyBench()
    {
        var api = new FakeBenchApi();
        var state = new BenchesState(
            api,
            new FakeWorkspaceApi(),
            new OperationFeedState(new FakeOperationApi(), new FakeEvents()));
        var bench = new BenchInfo(1, BenchState.Available, BenchHealth.Dirty, "/benches/bench-001", null,
            DateTimeOffset.UtcNow, null, "Dirty.");
        BenchRemovalPrompt? prompt = null;

        var removed = await state.RemoveWithConfirmationAsync(bench, p =>
        {
            prompt = p;
            return Task.FromResult(true);
        });

        Assert.True(removed);
        Assert.NotNull(prompt);
        Assert.True(prompt!.Force);
        Assert.Equal(new BenchRemovalRequest(1, true), Assert.Single(api.Removals));
    }

    [Fact]
    public async Task RemoveUnusedAsync_PreservesPerBenchResults()
    {
        var expected = new[]
        {
            new BenchRemovalResult(1, true, null),
            new BenchRemovalResult(2, false, new KitchenError(
                KitchenErrorCode.BenchBusy,
                "Bench is busy.",
                "Worktree is not removable.",
                "Inspect the bench.",
                null))
        };
        var api = new FakeBenchApi
        {
            RemoveUnusedResult = Result<BenchRemovalReport>.Ok(new BenchRemovalReport(expected))
        };
        var state = new BenchesState(
            api,
            new FakeWorkspaceApi(),
            new OperationFeedState(new FakeOperationApi(), new FakeEvents()));

        await state.RemoveUnusedAsync();

        Assert.Equal(expected, state.RemovalResults);
        Assert.False(state.IsRemovingAll);
    }

    [Fact]
    public async Task BenchesLoadAsync_ClearsLoadingForFailureCancellationAndException()
    {
        var api = new FakeBenchApi
        {
            GetHandler = _ => Task.FromResult(
                Result<BenchList>.Fail(KitchenErrorCode.Unexpected, "Temporary failure."))
        };
        var state = new BenchesState(
            api,
            new FakeWorkspaceApi(),
            new OperationFeedState(new FakeOperationApi(), new FakeEvents()));

        await state.LoadAsync(CancellationToken.None);
        Assert.False(state.IsLoading);
        Assert.Equal("Temporary failure.", state.ErrorMessage);

        api.GetHandler = _ => Task.FromResult(Result<BenchList>.Ok(new BenchList([], new KitchenCapacity(0, 0, 15, 20))));
        await state.LoadAsync(CancellationToken.None);
        Assert.False(state.IsLoading);
        Assert.Null(state.ErrorMessage);

        api.GetHandler = ct => Task.FromCanceled<Result<BenchList>>(ct);
        await LoadAssertions.AssertCanceledAsync(state.LoadAsync, () => state.IsLoading);

        api.GetHandler = _ => Task.FromException<Result<BenchList>>(new InvalidOperationException("Thrown failure."));
        await state.LoadAsync(CancellationToken.None);
        Assert.False(state.IsLoading);
        Assert.Equal("Thrown failure.", state.ErrorMessage);
    }

    [Fact]
    public async Task OpenBenchAsync_PassesBenchReferenceAndTarget()
    {
        var workspace = new FakeWorkspaceApi();
        var state = new BenchesState(
            new FakeBenchApi(),
            workspace,
            new OperationFeedState(new FakeOperationApi(), new FakeEvents()));
        var bench = new BenchRef(2, "/custom/benches/bench-002", BenchState.Available, BenchHealth.Ok);

        await state.OpenBenchAsync(bench, WorkspaceTarget.Editor);

        Assert.Equal((bench, WorkspaceTarget.Editor), Assert.Single(workspace.OpenedBenches));
    }

    [Fact]
    public async Task LogbookLoadAsync_ClearsLoadingForFailureCancellationAndException()
    {
        var api = new FakeLogbookApi
        {
            GetHandler = _ => Task.FromResult(
                Result<Logbook>.Fail(KitchenErrorCode.Unexpected, "Temporary failure."))
        };
        var state = new LogbookState(api);

        await state.LoadAsync(CancellationToken.None);
        Assert.False(state.IsLoading);
        Assert.Equal("Temporary failure.", state.ErrorMessage);

        api.GetHandler = _ => Task.FromResult(Result<Logbook>.Ok(new Logbook([])));
        await state.LoadAsync(CancellationToken.None);
        Assert.False(state.IsLoading);
        Assert.Null(state.ErrorMessage);

        api.GetHandler = ct => Task.FromCanceled<Result<Logbook>>(ct);
        await LoadAssertions.AssertCanceledAsync(state.LoadAsync, () => state.IsLoading);

        api.GetHandler = _ => Task.FromException<Result<Logbook>>(new InvalidOperationException("Thrown failure."));
        await state.LoadAsync(CancellationToken.None);
        Assert.False(state.IsLoading);
        Assert.Equal("Thrown failure.", state.ErrorMessage);
    }
}

public class KitchenSetupStateTests
{
    [Fact]
    public async Task LoadAsync_ClearsLoadingForFailureCancellationAndException()
    {
        var api = new FakeSetupApi(null)
        {
            GetHandler = _ => Task.FromResult(
                Result<KitchenProfile?>.Fail(KitchenErrorCode.Unexpected, "Temporary failure."))
        };
        var state = new KitchenSetupState(api, new FakeRefsApi());

        await state.LoadAsync(CancellationToken.None);
        Assert.False(state.IsLoading);
        Assert.Equal("Temporary failure.", state.ErrorMessage);

        api.GetHandler = _ => Task.FromResult(Result<KitchenProfile?>.Ok(
            new KitchenProfile(1, "Repo", "/repo", "main", "", 15, 20, null)));
        await state.LoadAsync(CancellationToken.None);
        Assert.False(state.IsLoading);
        Assert.Null(state.ErrorMessage);

        api.GetHandler = ct => Task.FromCanceled<Result<KitchenProfile?>>(ct);
        await LoadAssertions.AssertCanceledAsync(state.LoadAsync, () => state.IsLoading);

        api.GetHandler = _ => Task.FromException<Result<KitchenProfile?>>(
            new InvalidOperationException("Thrown failure."));
        await state.LoadAsync(CancellationToken.None);
        Assert.False(state.IsLoading);
        Assert.Equal("Thrown failure.", state.ErrorMessage);
    }

    [Fact]
    public async Task LoadAsync_PreselectsSuggestedThenLocalRef()
    {
        var refs = new FakeRefsApi();
        var setupApi = new FakeSetupApi(null);
        var state = new KitchenSetupState(setupApi, refs);

        await state.LoadAsync(CancellationToken.None);
        Assert.Equal("main", state.DefaultBaseRef);
    }

    [Fact]
    public async Task SaveAsync_RejectsInvalidLimits()
    {
        var state = new KitchenSetupState(new FakeSetupApi(null), new FakeRefsApi());
        state.BenchWarningLimit = "0";
        state.BenchMaxLimit = "20";

        var saved = await state.SaveAsync();
        Assert.False(saved);
        Assert.NotNull(state.SaveError);
    }

    [Fact]
    public async Task SaveAsync_AppliesValidRequest()
    {
        var setupApi = new FakeSetupApi(new KitchenProfile(1, "Repo", "/repo", "main", "echo hi", 10, 12, null));
        var state = new KitchenSetupState(setupApi, new FakeRefsApi());
        state.DefaultBaseRef = "main";
        state.SetupScript = "echo hi";
        state.BenchWarningLimit = "10";
        state.BenchMaxLimit = "12";

        var saved = await state.SaveAsync();
        Assert.True(saved);
        Assert.NotNull(setupApi.LastRequest);
        Assert.Equal(10, setupApi.LastRequest!.BenchWarningLimit);
        Assert.Equal(12, setupApi.LastRequest.BenchMaxLimit);
    }
}

public class SettingsStateTests
{
    [Fact]
    public async Task LoadAsync_ClearsLoadingForFailureCancellationAndException()
    {
        var appSettings = new FakeAppSettingsApi
        {
            GetHandler = _ => Task.FromResult(
                Result<AppSettings>.Fail(KitchenErrorCode.Unexpected, "Temporary failure."))
        };
        var state = new SettingsState(new FakeSetupApi(null), appSettings, new FakeAgentProfilesApi());

        await state.LoadAsync(CancellationToken.None);
        Assert.False(state.IsLoading);
        Assert.Equal("Temporary failure.", state.ErrorMessage);

        appSettings.GetHandler = _ => Task.FromResult(Result<AppSettings>.Ok(new AppSettings("code", "terminal")));
        await state.LoadAsync(CancellationToken.None);
        Assert.False(state.IsLoading);
        Assert.Null(state.ErrorMessage);

        appSettings.GetHandler = ct => Task.FromCanceled<Result<AppSettings>>(ct);
        await LoadAssertions.AssertCanceledAsync(state.LoadAsync, () => state.IsLoading);

        appSettings.GetHandler = _ => Task.FromException<Result<AppSettings>>(
            new InvalidOperationException("Thrown failure."));
        await state.LoadAsync(CancellationToken.None);
        Assert.False(state.IsLoading);
        Assert.Equal("Thrown failure.", state.ErrorMessage);
    }

    [Fact]
    public async Task SaveAsync_SendsNullForBlankCommands()
    {
        var appSettings = new FakeAppSettingsApi();
        var state = new SettingsState(new FakeSetupApi(null), appSettings, new FakeAgentProfilesApi())
        {
            EditorCommand = "  ",
            TerminalCommand = "  "
        };

        Assert.True(await state.SaveAsync());
        Assert.NotNull(appSettings.LastSaved);
        Assert.Null(appSettings.LastSaved!.EditorCommand);
        Assert.Null(appSettings.LastSaved.TerminalCommand);
    }

    [Fact]
    public async Task SaveAsync_SurfacesAppSettingsFailure()
    {
        var appSettings = new FakeAppSettingsApi
        {
            SaveResult = Result.Fail(KitchenErrorCode.Unexpected, "Settings could not be saved.")
        };
        var state = new SettingsState(new FakeSetupApi(null), appSettings, new FakeAgentProfilesApi());

        var saved = await state.SaveAsync();

        Assert.False(saved);
        Assert.Equal("Settings could not be saved.", state.SaveError);
    }

    [Fact]
    public async Task SaveAgentProfileAsync_PassesArgumentsAsSeparateValues()
    {
        var agentProfiles = new FakeAgentProfilesApi();
        var state = new SettingsState(new FakeSetupApi(null), new FakeAppSettingsApi(), agentProfiles)
        {
            AgentProfileName = "Local agent",
            AgentExecutablePath = "/usr/bin/agent",
            AgentArguments = "--mode\nsafe value"
        };

        Assert.True(await state.SaveAgentProfileAsync());
        var profile = Assert.Single(agentProfiles.SavedProfiles);
        Assert.Equal(new[] { "--mode", "safe value" }, profile.Arguments);
        Assert.Equal(profile.Id, state.SelectedAgentProfileId);
        Assert.Null(state.AgentProfileError);
    }

    [Fact]
    public async Task RemoveAgentProfileAsync_ClearsTheSelectedProfile()
    {
        var agentProfiles = new FakeAgentProfilesApi();
        var profile = new AgentProfile("profile", "Agent", "agent", []);
        await agentProfiles.SaveAsync(profile, CancellationToken.None);
        var state = new SettingsState(new FakeSetupApi(null), new FakeAppSettingsApi(), agentProfiles);
        state.EditAgentProfile(profile);

        Assert.True(await state.RemoveAgentProfileAsync(profile.Id));
        Assert.Empty(state.AgentProfiles);
        Assert.Empty(state.SelectedAgentProfileId);
        Assert.Empty(state.AgentProfileName);
    }
}

public class KitchenPickerStateTests
{
    [Fact]
    public async Task LoadRecentAsync_ClearsLoadingForFailureCancellationAndException()
    {
        var runtime = new FakeKitchenRuntime
        {
            RecentHandler = _ => Task.FromResult(
                Result<IReadOnlyList<RecentKitchen>>.Fail(KitchenErrorCode.Unexpected, "Temporary failure."))
        };
        var state = new KitchenPickerState(runtime, _ => Task.FromResult(
            new KitchenOpenResult(KitchenOpenStatus.Failed, null, null)));

        await state.LoadRecentAsync(CancellationToken.None);
        Assert.False(state.IsLoading);
        Assert.Equal("Temporary failure.", state.ErrorMessage);

        runtime.RecentHandler = _ => Task.FromResult(
            Result<IReadOnlyList<RecentKitchen>>.Ok(Array.Empty<RecentKitchen>()));
        await state.LoadRecentAsync(CancellationToken.None);
        Assert.False(state.IsLoading);
        Assert.Null(state.ErrorMessage);

        runtime.RecentHandler = ct => Task.FromCanceled<Result<IReadOnlyList<RecentKitchen>>>(ct);
        await LoadAssertions.AssertCanceledAsync(state.LoadRecentAsync, () => state.IsLoading);

        runtime.RecentHandler = _ => Task.FromException<Result<IReadOnlyList<RecentKitchen>>>(
            new InvalidOperationException("Thrown failure."));
        await state.LoadRecentAsync(CancellationToken.None);
        Assert.False(state.IsLoading);
        Assert.Equal("Thrown failure.", state.ErrorMessage);
    }

    [Fact]
    public async Task OpenFolderAsync_ActivatedExistingInstance_IsNotAnError()
    {
        var state = new KitchenPickerState(
            new FakeKitchenRuntime(),
            _ => Task.FromResult(new KitchenOpenResult(
                KitchenOpenStatus.ActivatedExistingInstance,
                null,
                null)));

        var opened = await state.OpenFolderAsync("/repo");

        Assert.True(opened);
        Assert.Null(state.OpenError);
        Assert.NotNull(state.OpenNotice);
        Assert.False(state.IsOpening);
    }

    [Fact]
    public async Task OpenFolderAsync_ShowsOpenFailure()
    {
        var state = new KitchenPickerState(
            new FakeKitchenRuntime(),
            _ => Task.FromResult(new KitchenOpenResult(
                KitchenOpenStatus.Failed,
                null,
                new KitchenError(KitchenErrorCode.NotAGitRepository, "Choose a git repository.", null, null, null))));
        var opened = await state.OpenFolderAsync(" /not-a-repository ");

        Assert.False(opened);
        Assert.Equal("Choose a git repository.", state.OpenError);
        Assert.False(state.IsOpening);
    }
}

public sealed class FakeKitchenRuntime : IKitchenRuntime
{
    public IAppSettingsApi Settings => null!;

    public IAgentProfilesApi AgentProfiles => null!;

    public Func<CancellationToken, Task<Result<IReadOnlyList<RecentKitchen>>>>? RecentHandler { get; set; }

    public Task<KitchenOpenResult> OpenKitchenAsync(string folderPath, CancellationToken ct) =>
        Task.FromResult(new KitchenOpenResult(KitchenOpenStatus.Failed, null, null));

    public Task CloseKitchenAsync() => Task.CompletedTask;

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    public Task<Result<IReadOnlyList<RecentKitchen>>> GetRecentAsync(CancellationToken ct) =>
        RecentHandler?.Invoke(ct)
        ?? Task.FromResult(Result<IReadOnlyList<RecentKitchen>>.Ok(Array.Empty<RecentKitchen>()));
}

public sealed class FakeSetupApi(KitchenProfile? profile) : IKitchenSetupApi
{
    public SaveKitchenSetupRequest? LastRequest { get; private set; }

    public Func<CancellationToken, Task<Result<KitchenProfile?>>>? GetHandler { get; set; }

    public Task<Result<KitchenProfile?>> GetProfileAsync(CancellationToken ct) =>
        GetHandler?.Invoke(ct) ?? Task.FromResult(Result<KitchenProfile?>.Ok(profile));

    public Task<Result<KitchenProfile>> SaveSetupAsync(SaveKitchenSetupRequest request, CancellationToken ct)
    {
        LastRequest = request;
        return Task.FromResult(Result<KitchenProfile>.Ok(profile ?? new KitchenProfile(1, "Repo", "/repo", request.DefaultBaseRef, request.SetupScript, request.BenchWarningLimit, request.BenchMaxLimit, request.BenchRoot)));
    }
}

public sealed class FakeAppSettingsApi : IAppSettingsApi
{
    public Result SaveResult { get; set; } = Result.Ok();

    public Func<CancellationToken, Task<Result<AppSettings>>>? GetHandler { get; set; }

    public Task<Result<AppSettings>> GetAsync(CancellationToken ct) =>
        GetHandler?.Invoke(ct) ?? Task.FromResult(Result<AppSettings>.Ok(new AppSettings(null, null)));

    public AppSettings? LastSaved { get; private set; }

    public Task<Result> SaveAsync(AppSettings settings, CancellationToken ct)
    {
        LastSaved = settings;
        return Task.FromResult(SaveResult);
    }
}

public sealed class FakeAgentProfilesApi : IAgentProfilesApi
{
    private readonly List<AgentProfile> _profiles = [];

    public IReadOnlyList<AgentProfile> Profiles
    {
        get => _profiles;
        set
        {
            _profiles.Clear();
            _profiles.AddRange(value);
        }
    }

    public IReadOnlyList<AgentProfile> SavedProfiles => _profiles;

    public Task<Result<IReadOnlyList<AgentProfile>>> ListAsync(CancellationToken ct) =>
        Task.FromResult(Result<IReadOnlyList<AgentProfile>>.Ok(_profiles.ToArray()));

    public Task<Result<AgentProfile>> SaveAsync(AgentProfile profile, CancellationToken ct)
    {
        _profiles.RemoveAll(existing => existing.Id == profile.Id);
        _profiles.Add(profile);
        return Task.FromResult(Result<AgentProfile>.Ok(profile));
    }

    public Task<Result> RemoveAsync(string id, CancellationToken ct)
    {
        var removed = _profiles.RemoveAll(profile => profile.Id == id) > 0;
        return Task.FromResult(removed
            ? Result.Ok()
            : Result.Fail(KitchenErrorCode.AgentProfileNotFound, "Not found."));
    }
}

public static class LoadAssertions
{
    public static async Task AssertCanceledAsync(
        Func<CancellationToken, Task> load,
        Func<bool> isLoading)
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => load(cancellation.Token));
        Assert.False(isLoading());
    }
}

public static class StateTestHelpers
{
    public static OrderDetail CreateOrderDetail(long number) =>
        new(number, $"Order {number}", OrderStatus.Active, null, "main",
            new BenchInfo(1, BenchState.Occupied, BenchHealth.Ok, "/benches/bench-001", number,
                DateTimeOffset.UtcNow, null, null),
            DateTimeOffset.UtcNow, null, null, null);
}
