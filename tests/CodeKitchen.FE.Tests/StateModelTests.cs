using System.Runtime.CompilerServices;
using CodeKitchen.Contracts.Api;
using CodeKitchen.Contracts.Benches;
using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Events;
using CodeKitchen.Contracts.Git;
using CodeKitchen.Contracts.Kitchens;
using CodeKitchen.Contracts.Operations;
using CodeKitchen.Contracts.Orders;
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

    public KitchenShellState Shell { get; } = new();

    public OperationFeedState Feed { get; } = new(new FakeOperationApi(), new FakeEvents());

    public OrderBoardState BoardState { get; }

    public TestBed()
    {
        BoardState = new OrderBoardState(Board, Orders, Refs, Workspace, Feed);
    }

}

public class OrderBoardStateTests
{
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
        var state = new SettingsState(new FakeSetupApi(null), appSettings);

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
        var state = new SettingsState(new FakeSetupApi(null), appSettings)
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
        var state = new SettingsState(new FakeSetupApi(null), appSettings);

        var saved = await state.SaveAsync();

        Assert.False(saved);
        Assert.Equal("Settings could not be saved.", state.SaveError);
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

    public Func<CancellationToken, Task<Result<IReadOnlyList<RecentKitchen>>>>? RecentHandler { get; set; }

    public Task<KitchenOpenResult> OpenKitchenAsync(string folderPath, CancellationToken ct) =>
        Task.FromResult(new KitchenOpenResult(KitchenOpenStatus.Failed, null, null));

    public Task CloseKitchenAsync() => Task.CompletedTask;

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
