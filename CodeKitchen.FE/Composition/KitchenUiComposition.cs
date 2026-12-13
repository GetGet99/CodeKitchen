using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Composition;

public sealed class KitchenUiComposition : IAsyncDisposable
{
    private readonly IKitchenRuntime _runtime;
    private readonly WindowDialogService _dialogs;
    private readonly WindowFolderPickerService _folderPicker;
    private readonly KitchenShellState _shell = new();
    private readonly ToastsState _toasts = new();
    private IKitchenSession? _session;
    private CancellationTokenSource? _eventsCts;
    private Task? _eventLoop;
    private OperationFeedState? _operationFeed;
    private string? _currentFolder;
    private KitchenShell? _kitchenShell;

    public KitchenUiComposition(
        IKitchenRuntime runtime,
        WindowDialogService dialogs,
        WindowFolderPickerService folderPicker)
    {
        _runtime = runtime;
        _dialogs = dialogs;
        _folderPicker = folderPicker;
    }

    public event Action<UIElement>? ContentChanged;

    public async Task<KitchenOpenResult> OpenFolderAsync(string folder)
    {
        var opened = await OpenKitchenAsync(folder);
        if (opened.Status == KitchenOpenStatus.Opened && _session is not null)
        {
            ContentChanged?.Invoke(CreateKitchenShell());
        }

        return opened;
    }

    public KitchenShellState Shell => _shell;

    public ToastsState Toasts => _toasts;

    public UIElement CreatePicker() =>
        new KitchenPickerPage(
            new KitchenPickerState(_runtime, OpenFolderAsync),
            _folderPicker).MarkupNode;

    public UIElement CreateKitchenShell()
    {
        var session = _session ?? throw new InvalidOperationException("No kitchen is open.");

        var feed = new OperationFeedState(session.Operations, session.Events);
        feed.StartEvents();
        _operationFeed = feed;

        var board = new OrderBoardState(session.Board, session.Orders, session.Refs, session.Workspace, feed, _shell, _toasts);
        var benches = new BenchesState(session.Benches, feed, _shell, _toasts);
        var logbook = new LogbookState(session.Logbook);
        var orderDetails = new OrderDetailsState(session.Orders, feed, _shell, _toasts);

        _eventsCts = new CancellationTokenSource();
        var token = _eventsCts.Token;
        _eventLoop = RunEventLoopAsync(session, board, benches, logbook, token);

        _kitchenShell?.Dispose();
        var kitchenShell = new KitchenShell(
            _shell,
            new KitchenSetupState(session.Setup, session.Refs, _shell, _toasts),
            board,
            orderDetails,
            benches,
            logbook,
            new SettingsState(session.Setup, _runtime.Settings, _toasts),
            feed,
            _dialogs);
        _kitchenShell = kitchenShell;
        kitchenShell.CloseKitchenRequested += CloseKitchenToPickerAsync;
        return kitchenShell.MarkupNode;
    }

    public async Task<KitchenOpenResult> OpenKitchenAsync(string folder)
    {
        await ClearUiSessionAsync();
        var opened = await _runtime.OpenKitchenAsync(folder, CancellationToken.None);
        if (opened.Status == KitchenOpenStatus.ActivatedExistingInstance)
        {
            return opened;
        }

        if (opened.Status == KitchenOpenStatus.Failed)
        {
            _toasts.Add(opened.Error?.Message ?? "Could not open the kitchen.");
            return opened;
        }

        _session = opened.Session!;
        _currentFolder = folder;
        _shell.ClearKitchen();

        var profile = await _session.Setup.GetProfileAsync(CancellationToken.None);
        if (profile.IsSuccess && profile.Value is { } p)
        {
            _shell.SetKitchen(p.Name, 0, p.BenchWarningLimit);
            _shell.Navigate(KitchenPage.Board);
        }
        else
        {
            _shell.SetKitchen("Kitchen", 0, 15);
            _shell.Navigate(KitchenPage.Setup);
        }

        return opened;
    }

    public async Task ReopenCurrentAsync()
    {
        if (_currentFolder is null)
        {
            return;
        }

        await OpenKitchenAsync(_currentFolder);
    }

    private static async Task RunEventLoopAsync(
        IKitchenSession session,
        OrderBoardState board,
        BenchesState benches,
        LogbookState logbook,
        CancellationToken ct)
    {
        try
        {
            await foreach (var evt in session.Events.ReadAllAsync(ct))
            {
                switch (evt)
                {
                    case OrderChanged changed:
                        await board.LoadAsync(ct);
                        if (changed.Change == OrderChange.Finished)
                        {
                            await logbook.LoadAsync(ct);
                        }

                        break;
                    case BenchChanged:
                        await board.LoadAsync(ct);
                        await benches.LoadAsync(ct);
                        break;
                    case KitchenReconciled:
                        await board.LoadAsync(ct);
                        await benches.LoadAsync(ct);
                        await logbook.LoadAsync(ct);
                        break;
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    public async Task CloseSessionAsync()
    {
        try
        {
            await ClearUiSessionAsync();
        }
        finally
        {
            await _runtime.CloseKitchenAsync();
        }
    }

    private async Task ClearUiSessionAsync()
    {
        _eventsCts?.Cancel();
        try
        {
            if (_eventLoop is not null)
            {
                await _eventLoop;
            }
        }
        finally
        {
            _eventLoop = null;
            _eventsCts?.Dispose();
            _eventsCts = null;
            try
            {
                if (_operationFeed is not null)
                {
                    await _operationFeed.StopEventsAsync();
                }
            }
            finally
            {
                _operationFeed = null;
                _kitchenShell?.Dispose();
                _kitchenShell = null;
                _session = null;
                _currentFolder = null;
                _shell.ClearKitchen();
            }
        }
    }

    private async Task CloseKitchenToPickerAsync()
    {
        await CloseSessionAsync();
        ContentChanged?.Invoke(CreatePicker());
    }

    public async ValueTask DisposeAsync()
    {
        await CloseSessionAsync();
        await _toasts.DisposeAsync();
    }
}
