using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Composition;

public sealed class KitchenUiComposition : IAsyncDisposable
{
    private readonly IKitchenRuntime _runtime;
    private readonly WindowDialogService _dialogs;
    private readonly WindowFolderPickerService _folderPicker;
    private readonly ILogger<KitchenUiComposition> _logger;
    private readonly KitchenShellState _shell = new();
    private readonly ToastsState _toasts = new();
    private IKitchenSession? _session;
    private CancellationTokenSource? _eventsCts;
    private Task? _eventLoop;
    private CancellationTokenSource? _activationCts;
    private Task? _activationLoop;
    private Task? _chatStatusLoop;
    private OperationFeedState? _operationFeed;
    private OrderChatState? _orderChatState;
    private string? _currentFolder;
    private KitchenShell? _kitchenShell;
    private KitchenPickerPage? _pickerPage;

    public KitchenUiComposition(
        IKitchenRuntime runtime,
        WindowDialogService dialogs,
        WindowFolderPickerService folderPicker,
        ILogger<KitchenUiComposition> logger)
    {
        _runtime = runtime;
        _dialogs = dialogs;
        _folderPicker = folderPicker;
        _logger = logger;
    }

    public event Action<UIElement>? ContentChanged;

    public event Action? ActivationRequested;

    public async Task<KitchenOpenResult> OpenFolderAsync(string folder)
    {
        var opened = await OpenKitchenAsync(folder);
        if (opened.Status == KitchenOpenStatus.Opened && _session is not null)
        {
            DisposePickerPage();
            ContentChanged?.Invoke(CreateKitchenShell());
            await _kitchenShell!.ActivateCurrentPageAsync();
        }

        return opened;
    }

    public KitchenShellState Shell => _shell;

    public ToastsState Toasts => _toasts;

    public async Task<UIElement> CreatePickerAsync(CancellationToken ct)
    {
        DisposePickerPage();
        _pickerPage = new KitchenPickerPage(
            new KitchenPickerState(_runtime, OpenFolderAsync),
            _folderPicker);
        await _pickerPage.ActivateAsync(ct);
        return _pickerPage.MarkupNode;
    }

    public UIElement CreateKitchenShell()
    {
        var session = _session ?? throw new InvalidOperationException("No kitchen is open.");

        var feed = new OperationFeedState(session.Operations, session.Events);
        feed.StartEvents();
        _operationFeed = feed;

        var orderChat = new OrderChatState(session.Chat, _runtime.AgentProfiles);
        _orderChatState = orderChat;
        var board = new OrderBoardState(
            session.Board,
            session.Orders,
            session.Refs,
            session.Workspace,
            session.Chat,
            feed);
        var benches = new BenchesState(session.Benches, session.Workspace, feed);
        var logbook = new LogbookState(session.Logbook);
        var orderDetails = new OrderDetailsState(session.Orders, feed);

        _eventsCts = new CancellationTokenSource();
        var token = _eventsCts.Token;
        _eventLoop = RunEventLoopAsync(session, board, benches, logbook, orderDetails, orderChat, token);
        _chatStatusLoop = RunChatStatusLoopAsync(session.Chat, board, orderChat, token);

        _activationCts = new CancellationTokenSource();
        _activationLoop = RunActivationLoopAsync(session, _activationCts.Token);

        var kitchenShell = new KitchenShell(
            _shell,
            new KitchenSetupState(session.Setup, session.Refs),
            board,
            orderDetails,
            orderChat,
            benches,
            logbook,
            new SettingsState(session.Setup, _runtime.Settings, _runtime.AgentProfiles),
            feed,
            _dialogs,
            _toasts);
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
            return opened;
        }

        _session = opened.Session!;
        _currentFolder = folder;
        _shell.ClearKitchen();

        var profile = await _session.Setup.GetProfileAsync(CancellationToken.None);
        if (profile.IsSuccess && profile.Value is { } p)
        {
            _shell.SetKitchen(p.Name);
            _shell.SetRoute(KitchenPage.Board, null);
        }
        else
        {
            _shell.SetKitchen("Kitchen");
            _shell.SetRoute(KitchenPage.Setup, null);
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

    private async Task RunActivationLoopAsync(IKitchenSession session, CancellationToken ct)
    {
        try
        {
            await foreach (var _ in session.Activation.ReadAsync(ct))
            {
                try
                {
                    ActivationRequested?.Invoke();
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "The activated window could not be focused.");
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "The kitchen activation stream stopped unexpectedly.");
        }
    }

    private async Task RunEventLoopAsync(
        IKitchenSession session,
        OrderBoardState board,
        BenchesState benches,
        LogbookState logbook,
        OrderDetailsState orderDetails,
        OrderChatState orderChat,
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
                        if (_shell.CurrentPage is KitchenPage.Order or KitchenPage.ChatSession
                            && _shell.SelectedOrderNumber == changed.OrderNumber)
                        {
                            await orderDetails.LoadAsync(changed.OrderNumber, ct);
                            await orderChat.LoadOrderAsync(
                                changed.OrderNumber,
                                orderDetails.Detail?.Status == OrderStatus.Active,
                                ct);
                        }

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
        catch (Exception ex)
        {
            _logger.LogError(ex, "The kitchen event stream stopped unexpectedly.");
            _toasts.Add($"Kitchen updates stopped: {ex.Message}");
        }
    }

    private async Task RunChatStatusLoopAsync(
        IChatApi chat,
        OrderBoardState board,
        OrderChatState orderChat,
        CancellationToken ct)
    {
        try
        {
            await foreach (var update in chat.SubscribeOrderStatusAsync(ct))
            {
                await board.RefreshChatStatusAsync(update.OrderNumber, ct);
                if (_shell.CurrentPage is KitchenPage.Order or KitchenPage.ChatSession
                    && _shell.SelectedOrderNumber == update.OrderNumber)
                {
                    await orderChat.RefreshSessionsAsync(update.OrderNumber, ct);
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "The chat status stream stopped unexpectedly.");
            _toasts.Add($"Chat status updates stopped: {ex.Message}");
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
        _activationCts?.Cancel();
        try
        {
            if (_eventLoop is not null)
            {
                await _eventLoop;
            }

            if (_chatStatusLoop is not null)
            {
                await _chatStatusLoop;
            }

            if (_activationLoop is not null)
            {
                await _activationLoop;
            }
        }
        finally
        {
            _eventLoop = null;
            _chatStatusLoop = null;
            _eventsCts?.Dispose();
            _eventsCts = null;
            _activationLoop = null;
            _activationCts?.Dispose();
            _activationCts = null;
            try
            {
                if (_orderChatState is not null)
                {
                    await _orderChatState.DisposeAsync();
                }

                _orderChatState = null;
                if (_operationFeed is not null)
                {
                    await _operationFeed.StopEventsAsync();
                }
            }
            finally
            {
                _operationFeed = null;
                if (_kitchenShell is not null)
                {
                    await _kitchenShell.DisposeAsync();
                }

                _kitchenShell = null;
                _session = null;
                _currentFolder = null;
                _shell.ClearKitchen();
                _toasts.Clear();
            }
        }
    }

    private async Task CloseKitchenToPickerAsync()
    {
        await CloseSessionAsync();
        ContentChanged?.Invoke(await CreatePickerAsync(CancellationToken.None));
    }

    private void DisposePickerPage()
    {
        _pickerPage?.DisposeEffects();
        _pickerPage = null;
    }

    public async ValueTask DisposeAsync()
    {
        await CloseSessionAsync();
        DisposePickerPage();
        await _toasts.DisposeAsync();
    }
}
