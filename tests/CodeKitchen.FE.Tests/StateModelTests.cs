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
            new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), null, null)],
        [new OrderCard(2, "Planned task", OrderStatus.Planned, null, null, null,
            new DateTimeOffset(2026, 12, 2, 0, 0, 0, TimeSpan.Zero), null, null)],
        new KitchenCapacity(2, 1, 15, 20));

    public Task<Result<OrderBoard>> GetAsync(CancellationToken ct) =>
        Task.FromResult(Result<OrderBoard>.Ok(Board));
}

public sealed class FakeOrderApi : IOrderApi
{
    public List<CreateOrderRequest> Creates { get; } = [];

    public List<StartOrderRequest> Starts { get; } = [];

    public List<FinishOrderRequest> Finishes { get; } = [];

    public List<long> Discards { get; } = [];

    public Result<OrderDetail> DetailResult { get; set; } =
        Result<OrderDetail>.Fail(KitchenErrorCode.OrderNotFound, "not found");

    public Result<OrderDetail> StartResult { get; set; } =
        Result<OrderDetail>.Ok(new OrderDetail(1, "Active task", OrderStatus.Active,
            "codekitchen/001-active-task", "main",
            new BenchInfo(1, BenchState.Occupied, BenchHealth.Ok, "/benches/bench-001", 1,
                new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), null, null),
            new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), null, null));

    public Task<Result<OrderDetail>> GetAsync(long orderNumber, CancellationToken ct) =>
        Task.FromResult(DetailResult);

    public Task<Result<OrderDetail>> CreateAsync(CreateOrderRequest request, CancellationToken ct)
    {
        Creates.Add(request);
        return Task.FromResult(Result<OrderDetail>.Ok(new OrderDetail(3, request.Title, OrderStatus.Planned, null, null, null, DateTimeOffset.UtcNow, null, null)));
    }

    public Task<Result<OrderDetail>> StartAsync(StartOrderRequest request)
    {
        Starts.Add(request);
        return Task.FromResult(StartResult);
    }

    public Task<Result<OrderDetail>> FinishAsync(FinishOrderRequest request)
    {
        Finishes.Add(request);
        return Task.FromResult(Result<OrderDetail>.Ok(new OrderDetail(request.OrderNumber, "task", OrderStatus.Served, null, null, null, DateTimeOffset.UtcNow, null, DateTimeOffset.UtcNow)));
    }

    public Task<Result<OrderDetail>> AbandonAndDiscardAsync(long orderNumber)
    {
        Discards.Add(orderNumber);
        return Task.FromResult(Result<OrderDetail>.Ok(new OrderDetail(orderNumber, "task", OrderStatus.Abandoned, null, null, null, DateTimeOffset.UtcNow, null, DateTimeOffset.UtcNow)));
    }
}

public sealed class FakeRefsApi : IGitRefsApi
{
    public Task<Result<RefCatalog>> GetAsync(CancellationToken ct) =>
        Task.FromResult(Result<RefCatalog>.Ok(new RefCatalog(["main"], [], "main", "main")));
}

public sealed class FakeWorkspaceApi : IWorkspaceApi
{
    public List<(long BenchNumber, WorkspaceTarget Target)> OpenedBenches { get; } = [];

    public Result OpenResult { get; set; } = Result.Ok();

    public Task<Result> OpenBenchAsync(long benchNumber, WorkspaceTarget target)
    {
        OpenedBenches.Add((benchNumber, target));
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

public sealed class TestBed : IDisposable
{
    public FakeBoardApi Board { get; } = new();

    public FakeOrderApi Orders { get; } = new();

    public FakeRefsApi Refs { get; } = new();

    public FakeWorkspaceApi Workspace { get; } = new();

    public KitchenShellState Shell { get; } = new();

    public ToastsState Toasts { get; } = new();

    public OperationFeedState Feed { get; } = new(new FakeOperationApi(), new FakeEvents());

    public OrderBoardState BoardState { get; }

    public TestBed()
    {
        BoardState = new OrderBoardState(Board, Orders, Refs, Workspace, Feed, Shell, Toasts);
    }

    public void Dispose() => Toasts.Dispose();
}

public class OrderBoardStateTests
{
    [Fact]
    public async Task OpenBenchAsync_UsesRequestedTarget()
    {
        using var bed = new TestBed();

        await bed.BoardState.OpenBenchAsync(1, WorkspaceTarget.Terminal);

        Assert.Equal((1, WorkspaceTarget.Terminal), Assert.Single(bed.Workspace.OpenedBenches));
    }

    [Fact]
    public async Task OpenBenchAsync_SurfacesLaunchFailure()
    {
        using var bed = new TestBed();
        bed.Workspace.OpenResult = Result.Fail(KitchenErrorCode.Unexpected, "Could not launch terminal.");

        await bed.BoardState.OpenBenchAsync(1, WorkspaceTarget.Terminal);

        Assert.Equal("Could not launch terminal.", bed.BoardState.ActionError);
    }

    [Fact]
    public async Task LoadAsync_PopulatesBoardAndCapacity()
    {
        using var bed = new TestBed();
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
        using var bed = new TestBed();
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
        using var bed = new TestBed();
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
        using var bed = new TestBed();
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
        using var bed = new TestBed();
        var card = bed.Board.Board.Active[0];

        await bed.BoardState.FinishAsync(card.Number, FinishDisposition.Abandoned);

        Assert.Equal(new FinishOrderRequest(card.Number, FinishDisposition.Abandoned), Assert.Single(bed.Orders.Finishes));
        Assert.Empty(bed.Orders.Discards);
    }

    [Fact]
    public async Task OpenStartDialog_PreparesDefaultRef()
    {
        using var bed = new TestBed();
        await bed.BoardState.OpenStartDialogAsync(2);

        Assert.Equal(2, bed.BoardState.StartingOrderNumber);
        Assert.Equal("main", bed.BoardState.StartBaseRef);
    }

    [Fact]
    public async Task CreateOrder_PreparesDraftAndCreates()
    {
        using var bed = new TestBed();
        bed.BoardState.OpenCreateDialog();
        Assert.Equal("", bed.BoardState.NewOrderTitle);

        bed.BoardState.NewOrderTitle = "Cook something";
        await bed.BoardState.CreateAsync();
        Assert.Equal("Cook something", Assert.Single(bed.Orders.Creates).Title);
    }

    [Fact]
    public async Task CreateOrder_RejectsEmptyTitle()
    {
        using var bed = new TestBed();
        bed.BoardState.OpenCreateDialog();
        bed.BoardState.NewOrderTitle = "   ";
        await bed.BoardState.CreateAsync();
        Assert.NotNull(bed.BoardState.CreateError);
    }
}

public class KitchenShellStateTests
{
    [Fact]
    public void Navigate_SwitchesPagesAndRemembersPrevious()
    {
        var shell = new KitchenShellState();
        Assert.Equal(KitchenPage.Picker, shell.CurrentPage);

        shell.Navigate(KitchenPage.Board);
        Assert.Equal(KitchenPage.Board, shell.CurrentPage);
        Assert.Equal(KitchenPage.Picker, shell.PreviousPage);

        shell.OpenOrder(42);
        Assert.Equal(KitchenPage.Order, shell.CurrentPage);
        Assert.Equal(42, shell.SelectedOrderNumber);

        shell.BackToBoard();
        Assert.Equal(KitchenPage.Board, shell.CurrentPage);
        Assert.Null(shell.SelectedOrderNumber);
    }

    [Fact]
    public void SetKitchen_RaisesWarningAtOrAboveLimit()
    {
        var shell = new KitchenShellState();
        shell.SetKitchen("Repo", 15, 15);
        Assert.True(shell.CapacityWarning);

        shell.SetKitchen("Repo", 14, 15);
        Assert.False(shell.CapacityWarning);
    }
}

public class OrderDetailsStateTests
{
    [Fact]
    public async Task AbandonAndDiscardAsync_AbandonsOrder()
    {
        await using var toasts = new ToastsState();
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
                null))
        };
        var state = new OrderDetailsState(
            orders,
            new OperationFeedState(new FakeOperationApi(), new FakeEvents()),
            new KitchenShellState(),
            toasts);

        await state.LoadAsync(orderNumber, CancellationToken.None);
        await state.AbandonAndDiscardAsync();

        Assert.Equal(orderNumber, Assert.Single(orders.Discards));
        Assert.Contains($"Order #{orderNumber:D3} abandoned.", toasts.Items);
    }
}

public class KitchenSetupStateTests
{
    [Fact]
    public async Task LoadAsync_PreselectsSuggestedThenLocalRef()
    {
        var refs = new FakeRefsApi();
        var setupApi = new FakeSetupApi(null);
        var state = new KitchenSetupState(setupApi, refs, new KitchenShellState(), new ToastsState());

        await state.LoadAsync(CancellationToken.None);
        Assert.Equal("main", state.DefaultBaseRef);
    }

    [Fact]
    public async Task SaveAsync_RejectsInvalidLimits()
    {
        var state = new KitchenSetupState(new FakeSetupApi(null), new FakeRefsApi(), new KitchenShellState(), new ToastsState());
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
        var state = new KitchenSetupState(setupApi, new FakeRefsApi(), new KitchenShellState(), new ToastsState());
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
    public async Task SaveAsync_SurfacesAppSettingsFailure()
    {
        await using var toasts = new ToastsState();
        var appSettings = new FakeAppSettingsApi
        {
            SaveResult = Result.Fail(KitchenErrorCode.Unexpected, "Settings could not be saved.")
        };
        var state = new SettingsState(new FakeSetupApi(null), appSettings, toasts);

        var saved = await state.SaveAsync();

        Assert.False(saved);
        Assert.Equal("Settings could not be saved.", state.SaveError);
        Assert.Empty(toasts.Items);
    }
}

public class KitchenPickerStateTests
{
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

    public Task<KitchenOpenResult> OpenKitchenAsync(string folderPath, CancellationToken ct) =>
        Task.FromResult(new KitchenOpenResult(KitchenOpenStatus.Failed, null, null));

    public Task CloseKitchenAsync() => Task.CompletedTask;

    public Task<Result<IReadOnlyList<RecentKitchen>>> GetRecentAsync(CancellationToken ct) =>
        Task.FromResult(Result<IReadOnlyList<RecentKitchen>>.Ok(Array.Empty<RecentKitchen>()));
}

public sealed class FakeSetupApi(KitchenProfile? profile) : IKitchenSetupApi
{
    public SaveKitchenSetupRequest? LastRequest { get; private set; }

    public Task<Result<KitchenProfile?>> GetProfileAsync(CancellationToken ct) =>
        Task.FromResult(Result<KitchenProfile?>.Ok(profile));

    public Task<Result<KitchenProfile>> SaveSetupAsync(SaveKitchenSetupRequest request, CancellationToken ct)
    {
        LastRequest = request;
        return Task.FromResult(Result<KitchenProfile>.Ok(profile ?? new KitchenProfile(1, "Repo", "/repo", request.DefaultBaseRef, request.SetupScript, request.BenchWarningLimit, request.BenchMaxLimit, request.BenchRoot)));
    }
}

public sealed class FakeAppSettingsApi : IAppSettingsApi
{
    public Result SaveResult { get; set; } = Result.Ok();

    public Task<Result<AppSettings>> GetAsync(CancellationToken ct) =>
        Task.FromResult(Result<AppSettings>.Ok(new AppSettings(null, null)));

    public Task<Result> SaveAsync(AppSettings settings, CancellationToken ct) =>
        Task.FromResult(SaveResult);
}
