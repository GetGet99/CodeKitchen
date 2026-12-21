using CodeKitchen.Contracts.Terminals;
using CodeKitchen.FE.Features.Terminals;
using CodeKitchen.FE.State;
using UnoTerminal.FE;
using TerminalGridSize = UnoTerminal.Contracts.TerminalSize;

namespace CodeKitchen.FE.Pages.Order;

[QuickMarkup("""
    bool IsOrderActive;
    string? ActionError;
    <root>
            <Grid HorizontalAlignment=Stretch VerticalAlignment=Stretch RowDefinitions=<>
                <RowDefinition Height=Auto />
                <RowDefinition />
            </>>
                <Border Grid.Row=0>
                    <InlineError Message=`ActionError ?? ""`
                                 Visibility=`Vis(ActionError is not null)` />
                </Border>
                tabView = <TabView Grid.Row=1 HorizontalAlignment=Stretch VerticalAlignment=Stretch
                                   IsAddTabButtonVisible=false CanReorderTabs=false
                                   TabStripHeader=<Button ToolTipService.ToolTip="Back to order board"
                                                           AutomationProperties.AutomationId="WorkspaceBack"
                                                           AutomationProperties.Name="Back to order board"
                                                       @Click+=`await RequestBoardAsync()`>
                                       <SymbolIcon Symbol=Back />
                                   </Button>
                                TabStripFooter=addButton=<SplitButton AutomationProperties.Name="New terminal"
                                                                     ToolTipService.ToolTip="New terminal"
                                                                     AutomationProperties.AutomationId="WorkspaceAdd"
                                                                     Visibility=`Vis(IsOrderActive)`
                                                                     Flyout=addMenu=<MenuFlyout Placement=BottomEdgeAlignedRight />
                                                                     @Click+=`await StartTerminalAsync()`>
                                    <SymbolIcon Symbol=Add />
                               </SplitButton>
                               @SelectionChanged+=`await OnTabSelectionChangedAsync()` />
        </Grid>
    </root>
    """)]
public sealed partial class OrderWorkspacePage : IQuickMarkupComponent<UIElement>, IAsyncDisposable
{
    private const string OrderTabId = "order";
    private const double TerminalMinimumHeight = 240;
    private long _orderNumber;
    private OrderDetailsState _orderState = null!;
    private OrderChatState _chat = null!;
    private IOrderTerminalApi _terminals = null!;
    private KitchenShellState _shell = null!;
    private WindowDialogService _dialogs = null!;
    private ToastsState _toasts = null!;
    private ILogger<OrderTerminalTransport> _terminalLogger = null!;
    private readonly Dictionary<string, ChatSessionPage> _chatPages = new(StringComparer.Ordinal);
    private readonly Dictionary<string, TerminalSurface> _terminalSurfaces = new(StringComparer.Ordinal);
    private IReadOnlyList<TerminalSessionSummary> _terminalSessions = [];
    private Task _tabCloseTask = Task.CompletedTask;
    private TabViewItem _orderTab = null!;
    private OrderPage _orderPage = null!;
    private bool _initializing;
    private bool _disposed;
    private readonly object _terminalStartLock = new();
    private Task _terminalStartTask = Task.CompletedTask;

    public event Func<KitchenRouteRequest, Task>? NavigationRequested;

    [QuickMarkupConstructor]
    private void Ctor(
        long orderNumber,
        OrderDetailsState orderState,
        OrderChatState orderChat,
        IOrderTerminalApi terminalApi,
        KitchenShellState shell,
        WindowDialogService windowDialogs,
        ToastsState toastState,
        ILogger<OrderTerminalTransport> terminalLogger)
    {
        _orderNumber = orderNumber;
        _orderState = orderState;
        _chat = orderChat;
        _terminals = terminalApi;
        _shell = shell;
        _dialogs = windowDialogs;
        _toasts = toastState;
        _terminalLogger = terminalLogger;
        _chat.SessionsChanged += OnChatSessionsChanged;
        _initializing = true;
        Init(orderNumber, orderState, orderChat, terminalApi, shell, windowDialogs, toastState, terminalLogger);
        tabView.TabCloseRequested += OnTabCloseRequested;
        _orderPage = new OrderPage(orderState, shell, windowDialogs, toastState);
        _orderPage.NavigationRequested += ForwardNavigationAsync;
        var orderScroll = new ScrollViewer
        {
            Content = _orderPage.MarkupNode,
            Padding = KitchenMetrics.PageInsets,
            VerticalScrollMode = ScrollMode.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollMode = ScrollMode.Disabled,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        _orderTab = CreateTab(OrderTabId, "Order", orderScroll, WorkspaceTabKind.Order, false, null);
        tabView.TabItems.Add(_orderTab);
        tabView.SelectedItem = _orderTab;
        _initializing = false;
    }

    private static Visibility Vis(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;

    public async Task ActivateAsync(CancellationToken ct)
    {
        await _orderPage.ActivateAsync(ct);
        if (_orderState.Detail is not { } detail)
        {
            IsOrderActive = false;
            _terminalSessions = [];
            await RemoveNonOrderTabsAsync();
            _shell.SetRoute(KitchenPage.Order, _orderNumber, null);
            RefreshAddMenu();
            return;
        }

        IsOrderActive = detail.Status == OrderStatus.Active && detail.Bench?.State == BenchState.Occupied;
        await _chat.LoadOrderAsync(_orderNumber, IsOrderActive, ct);
        SynchronizeChatTabs();

        if (!IsOrderActive)
        {
            _terminalSessions = [];
            ActionError = null;
            await RemoveNonOrderTabsAsync();
            _shell.SetRoute(KitchenPage.Order, _orderNumber, null);
            RefreshAddMenu();
            return;
        }

        ActionError = null;
        var terminalResult = await _terminals.ListSessionsAsync(_orderNumber, ct);
        if (terminalResult.IsSuccess)
        {
            _terminalSessions = terminalResult.Value!;
        }
        else
        {
            _terminalSessions = [];
            ActionError = KitchenErrorFormatter.Format(terminalResult.Error!);
        }

        var requestedSessionId = _shell.SelectedChatSessionId;
        if (requestedSessionId is not null
            && _chat.Sessions.FirstOrDefault(session => session.Id == requestedSessionId) is
                { Status: not ChatSessionStatus.Closed } requested)
        {
            await OpenChatTabAsync(requested.Id, requested.Title, ct);
        }
        else if (SelectedWorkspaceTab is { Kind: WorkspaceTabKind.Chat, SessionId: { } selectedId }
                 && _chat.Sessions.FirstOrDefault(session => session.Id == selectedId) is
                     { Status: not ChatSessionStatus.Closed })
        {
            _shell.SetRoute(KitchenPage.Order, _orderNumber, selectedId);
            await _chatPages[selectedId].ActivateAsync(ct);
        }
        else
        {
            _initializing = true;
            tabView.SelectedItem = _orderTab;
            _initializing = false;
            _shell.SetRoute(KitchenPage.Order, _orderNumber, null);
        }

        RefreshAddMenu();
    }

    public async Task OnOrderFinishedAsync()
    {
        IsOrderActive = false;
        _terminalSessions = [];
        await RemoveNonOrderTabsAsync();
        RefreshAddMenu();
    }

    private async Task OnTabSelectionChangedAsync()
    {
        if (_initializing || SelectedWorkspaceTab is not { } selected)
        {
            return;
        }

        if (selected.Kind == WorkspaceTabKind.Chat && selected.SessionId is { } sessionId)
        {
            if (_chat.Sessions.FirstOrDefault(session => session.Id == sessionId) is
                    { Status: not ChatSessionStatus.Closed }
                && _chatPages.TryGetValue(sessionId, out var page))
            {
                _shell.SetRoute(KitchenPage.Order, _orderNumber, sessionId);
                await page.ActivateAsync(CancellationToken.None);
                return;
            }

            _initializing = true;
            tabView.SelectedItem = _orderTab;
            _initializing = false;
            _shell.SetRoute(KitchenPage.Order, _orderNumber, null);
        }
        else
        {
            _shell.SetRoute(KitchenPage.Order, _orderNumber, null);
        }
    }

    private WorkspaceTab? SelectedWorkspaceTab => tabView.SelectedItem is TabViewItem { Tag: WorkspaceTab tab }
        ? tab
        : null;

    private Task StartTerminalAsync()
    {
        lock (_terminalStartLock)
        {
            if (!_terminalStartTask.IsCompleted)
            {
                return _terminalStartTask;
            }

            _terminalStartTask = StartTerminalCoreAsync();
            return _terminalStartTask;
        }
    }

    public async Task AwaitTerminalStartAsync()
    {
        Task start;
        lock (_terminalStartLock)
        {
            start = _terminalStartTask;
        }

        try
        {
            await start;
        }
        catch (Exception ex)
        {
            _terminalLogger.LogError(ex, "A terminal start failed while closing order {OrderNumber}.", _orderNumber);
            ActionError = ex.Message;
        }
    }

    private async Task StartTerminalCoreAsync()
    {
        if (!IsOrderActive)
        {
            return;
        }

        ActionError = null;
        var transport = new OrderTerminalTransport(_terminalLogger);
        var control = CreateTerminalControl(transport, $"Order{_orderNumber}Terminal");
        control.Opacity = 0;
        control.IsHitTestVisible = false;
        var startupSurface = new Grid();
        startupSurface.Children.Add(control);
        var startupIndicator = new ProgressRing
        {
            IsActive = true,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetName(startupIndicator, "Starting terminal");
        startupSurface.Children.Add(startupIndicator);

        var previousTab = tabView.SelectedItem;
        var pendingId = Guid.NewGuid().ToString("N");
        var pendingTab = CreateTab(
            $"terminal:starting:{pendingId}",
            "Starting terminal…",
            startupSurface,
            WorkspaceTabKind.Terminal,
            false,
            null);
        _initializing = true;
        tabView.TabItems.Add(pendingTab);
        tabView.SelectedItem = pendingTab;
        _initializing = false;

        ITerminalSessionConnection? startedConnection = null;
        try
        {
            var size = await WaitForTerminalSizeAsync(control, transport);
            var started = await _terminals.StartAsync(
                _orderNumber,
                new TerminalSize(size.Cols, size.Rows),
                CancellationToken.None);
            if (!started.IsSuccess)
            {
                RemovePendingTerminalTab(pendingTab, previousTab);
                control.DetachTransport();
                await transport.DisposeAsync();
                ActionError = KitchenErrorFormatter.Format(started.Error!);
                return;
            }

            startedConnection = started.Value!;
            transport.Attach(startedConnection);
            var summary = await FindTerminalSummaryAsync(startedConnection.Id, CancellationToken.None);
            var title = summary?.Title ?? $"Terminal {_terminalSessions.Count + 1}";
            startupSurface.Children.Remove(startupIndicator);
            control.Opacity = 1;
            control.IsHitTestVisible = true;
            control.Focus(FocusState.Programmatic);
            var workspaceTab = new WorkspaceTab(
                $"terminal:{startedConnection.Id}",
                WorkspaceTabKind.Terminal,
                startedConnection.Id);
            pendingTab.Header = title;
            pendingTab.Tag = workspaceTab;
            pendingTab.IsClosable = true;
            AutomationProperties.SetAutomationId(pendingTab, $"WorkspaceTab_{AutomationToken(workspaceTab.Id)}");
            AutomationProperties.SetName(pendingTab, title);
            RegisterTerminalSurface(startedConnection, transport, control, pendingTab, title);
            if (ReferenceEquals(tabView.SelectedItem, pendingTab))
            {
                _shell.SetRoute(KitchenPage.Order, _orderNumber, null);
            }

        }
        catch (Exception ex)
        {
            if (startedConnection is not null)
            {
                var stopped = await startedConnection.StopAsync();
                if (!stopped.IsSuccess)
                {
                    _terminalLogger.LogError(
                        "The terminal session {TerminalSessionId} could not be stopped after UI startup failed: {Error}",
                        startedConnection.Id,
                        stopped.Error!.Message);
                }
            }

            RemovePendingTerminalTab(pendingTab, previousTab);
            control.DetachTransport();
            await transport.DisposeAsync();
            _terminalLogger.LogError(ex, "Terminal startup failed for order {OrderNumber}.", _orderNumber);
            ActionError = ex.Message;
        }
    }

    private static Task<TerminalGridSize> WaitForTerminalSizeAsync(
        TerminalControl control,
        OrderTerminalTransport transport)
    {
        if (GetMeasuredTerminalSize(control, transport) is { } size)
        {
            return Task.FromResult(size);
        }

        var completion = new TaskCompletionSource<TerminalGridSize>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        void OnSizeChanged(object sender, SizeChangedEventArgs args) => CompleteWhenMeasured();
        void OnLoaded(object sender, RoutedEventArgs args) => CompleteWhenMeasured();
        void OnUnloaded(object sender, RoutedEventArgs args)
        {
            if (!completion.Task.IsCompleted)
            {
                completion.TrySetException(new InvalidOperationException(
                    "The terminal workspace closed before its initial size was measured."));
            }
        }

        void CompleteWhenMeasured()
        {
            if (GetMeasuredTerminalSize(control, transport) is { } current)
            {
                completion.TrySetResult(current);
            }
        }

        control.SizeChanged += OnSizeChanged;
        control.Loaded += OnLoaded;
        control.Unloaded += OnUnloaded;
        CompleteWhenMeasured();
        return AwaitMeasuredSizeAsync();

        async Task<TerminalGridSize> AwaitMeasuredSizeAsync()
        {
            try
            {
                return await completion.Task;
            }
            finally
            {
                control.SizeChanged -= OnSizeChanged;
                control.Loaded -= OnLoaded;
                control.Unloaded -= OnUnloaded;
            }
        }
    }

    private static TerminalGridSize? GetMeasuredTerminalSize(
        TerminalControl control,
        OrderTerminalTransport transport) =>
        control.ActualWidth > 0 && control.ActualHeight > 0
            ? transport.LastSize
            : null;

    private void RemovePendingTerminalTab(TabViewItem pendingTab, object? previousTab)
    {
        var wasSelected = ReferenceEquals(tabView.SelectedItem, pendingTab);
        _initializing = true;
        tabView.TabItems.Remove(pendingTab);
        if (wasSelected)
        {
            var restoredTab = previousTab is TabViewItem { Tag: WorkspaceTab } oldTab
                && tabView.TabItems.Contains(oldTab)
                    ? oldTab
                    : _orderTab;
            tabView.SelectedItem = restoredTab;
        }

        _initializing = false;
        if (wasSelected
            && _shell.CurrentPage == KitchenPage.Order
            && _shell.SelectedOrderNumber == _orderNumber
            && tabView.SelectedItem is TabViewItem { Tag: WorkspaceTab restoredWorkspaceTab })
        {
            _shell.SetRoute(
                KitchenPage.Order,
                _orderNumber,
                restoredWorkspaceTab.Kind == WorkspaceTabKind.Chat ? restoredWorkspaceTab.SessionId : null);
        }
    }

    private async Task ConnectTerminalAsync(string sessionId)
    {
        if (!IsOrderActive || _terminalSurfaces.ContainsKey(sessionId))
        {
            return;
        }

        ActionError = null;
        var connected = await _terminals.ConnectAsync(_orderNumber, sessionId, CancellationToken.None);
        if (!connected.IsSuccess)
        {
            ActionError = KitchenErrorFormatter.Format(connected.Error!);
            return;
        }

        var summary = _terminalSessions.FirstOrDefault(session => session.Id == sessionId);
        var title = summary?.Title ?? "Terminal";
        var transport = new OrderTerminalTransport(_terminalLogger);
        var control = CreateTerminalControl(transport, $"Order{_orderNumber}Terminal_{sessionId}");
        transport.Attach(connected.Value!);
        AddTerminalTab(connected.Value!, transport, control, title);
    }

    private TerminalControl CreateTerminalControl(OrderTerminalTransport transport, string automationId)
    {
        var control = new TerminalControl
        {
            IsTabStop = true,
            MinHeight = TerminalMinimumHeight,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch
        };
        AutomationProperties.SetName(control, $"Terminal for order #{_orderNumber:D3}");
        AutomationProperties.SetAutomationId(control, automationId);
        control.ImageFilePasteCallback = SavePastedImageAsync;
        control.AttachTransport(transport);
        control.Loaded += (_, _) =>
        {
            if (!_disposed && IsTerminalSurfaceRegistered(control) && !control.IsAttached)
            {
                control.AttachTransport(transport);
            }
        };
        control.Unloaded += (_, _) =>
        {
            if (!_disposed && IsTerminalSurfaceRegistered(control) && !control.IsAttached)
            {
                control.AttachTransport(transport);
            }
        };
        return control;
    }

    private async Task<string?> SavePastedImageAsync(byte[] pngBytes, CancellationToken ct)
    {
        var saved = await _terminals.SavePastedImageAsync(pngBytes, ct);
        if (!saved.IsSuccess)
        {
            _terminalLogger.LogWarning(
                "A pasted image could not be saved for order {OrderNumber}: {Error}",
                _orderNumber,
                KitchenErrorFormatter.Format(saved.Error!));
            return null;
        }

        return saved.Value;
    }

    private bool IsTerminalSurfaceRegistered(TerminalControl control) =>
        _terminalSurfaces.Values.Any(surface => ReferenceEquals(surface.Control, control));

    private void AddTerminalTab(
        ITerminalSessionConnection connection,
        OrderTerminalTransport transport,
        TerminalControl control,
        string title)
    {
        var tab = CreateTab(
            $"terminal:{connection.Id}",
            title,
            control,
            WorkspaceTabKind.Terminal,
            true,
            connection.Id);
        RegisterTerminalSurface(connection, transport, control, tab, title);
        tabView.TabItems.Add(tab);
        tabView.SelectedItem = tab;
    }

    private void RegisterTerminalSurface(
        ITerminalSessionConnection connection,
        OrderTerminalTransport transport,
        TerminalControl control,
        TabViewItem tab,
        string title)
    {
        var surface = new TerminalSurface(connection, transport, control, tab, title);
        _terminalSurfaces.Add(connection.Id, surface);
        transport.Closed += () => tabView.DispatcherQueue?.TryEnqueue(() =>
        {
            if (!_disposed
                && connection.State is (TerminalSessionState.Exited or TerminalSessionState.Failed))
            {
                tab.Header = $"{title} · {connection.State}";
                for (var index = 0; index < _terminalSessions.Count; index++)
                {
                    if (_terminalSessions[index].Id == connection.Id)
                    {
                        var updated = _terminalSessions.ToArray();
                        updated[index] = updated[index] with
                        {
                            State = connection.State,
                            ExitCode = connection.ExitCode
                        };
                        _terminalSessions = updated;
                        break;
                    }
                }

                RefreshAddMenu();
            }
        });
    }

    private async Task<TerminalSessionSummary?> FindTerminalSummaryAsync(string sessionId, CancellationToken ct)
    {
        var listed = await _terminals.ListSessionsAsync(_orderNumber, ct);
        if (!listed.IsSuccess)
        {
            return null;
        }

        _terminalSessions = listed.Value!;
        return _terminalSessions.FirstOrDefault(session => session.Id == sessionId);
    }

    private async Task CreateChatSessionAsync(string profileId)
    {
        if (!IsOrderActive)
        {
            return;
        }

        var profile = _chat.Profiles.FirstOrDefault(item => item.Id == profileId);
        if (profile is null)
        {
            ActionError = "The selected agent profile is no longer available.";
            return;
        }

        ActionError = null;
        _chat.SelectedProfile = profile;
        var preparation = await _chat.PrepareNewSessionAsync(CancellationToken.None);
        if (!preparation.IsSuccess || preparation.Value is not { } prepared)
        {
            ActionError = _chat.ActionError;
            return;
        }

        var accepted = prepared.RestoreWarning is null;
        if (prepared.RestoreWarning is { } warning)
        {
            var form = new NewChatSessionForm(_chat.Profiles, profile, warning);
            var dialog = new ContentDialog
            {
                Title = "Chat history cannot be restored",
                Content = form.MarkupNode,
                PrimaryButtonText = "Continue",
                SecondaryButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Secondary
            };
            AutomationProperties.SetAutomationId(dialog, "WorkspaceChatRestoreWarning");
            try
            {
                accepted = await _dialogs.ShowAsync(dialog) == ContentDialogResult.Primary;
            }
            catch
            {
                await _chat.CancelPreparationAsync(CancellationToken.None);
                throw;
            }
            finally
            {
                form.DisposeEffects();
            }
        }

        if (!accepted)
        {
            await _chat.CancelPreparationAsync(CancellationToken.None);
            return;
        }

        if (await _chat.CreatePreparedSessionAsync(true, CancellationToken.None)
            && _chat.SelectedSession is { } session)
        {
            _toasts.Add("Chat session created.");
            await OpenChatTabAsync(session.Id, session.Title, CancellationToken.None);
            RefreshAddMenu();
        }
        else
        {
            ActionError = _chat.ActionError;
        }
    }

    private async Task OpenChatSessionAsync(string sessionId)
    {
        var session = _chat.Sessions.FirstOrDefault(item => item.Id == sessionId);
        if (session is null || session.Status == ChatSessionStatus.Closed || !IsOrderActive)
        {
            return;
        }

        await OpenChatTabAsync(session.Id, session.Title, CancellationToken.None);
    }

    private async Task OpenChatTabAsync(string sessionId, string title, CancellationToken ct)
    {
        var tab = _chatPages.ContainsKey(sessionId)
            ? FindTab($"chat:{sessionId}")
            : null;
        ChatSessionPage page;
        _initializing = true;
        if (tab is null)
        {
            page = new ChatSessionPage(_orderState, _chat, _shell);
            page.NewChatRequested += ShowAddMenuAsync;
            _chatPages.Add(sessionId, page);
            tab = CreateTab(
                $"chat:{sessionId}",
                title,
                page.MarkupNode,
                WorkspaceTabKind.Chat,
                true,
                sessionId);
            tabView.TabItems.Add(tab);
        }
        else
        {
            tab.Header = title;
            page = _chatPages[sessionId];
        }

        tabView.SelectedItem = tab;
        _initializing = false;
        _shell.SetRoute(KitchenPage.Order, _orderNumber, sessionId);
        await page.ActivateAsync(ct);
    }

    private Task ShowAddMenuAsync()
    {
        addMenu.ShowAt(addButton);
        return Task.CompletedTask;
    }

    private void OnChatSessionsChanged()
    {
        if (_chat.OrderNumber != _orderNumber || _disposed)
        {
            return;
        }

        if (tabView.DispatcherQueue is { } dispatcher)
        {
            if (dispatcher.HasThreadAccess)
            {
                SynchronizeChatTabs();
            }
            else
            {
                dispatcher.TryEnqueue(SynchronizeChatTabs);
            }
        }
    }

    private void SynchronizeChatTabs()
    {
        if (_disposed)
        {
            return;
        }

        var closedChatIds = _chatPages.Keys
            .Where(id => _chat.Sessions.FirstOrDefault(session => session.Id == id) is
                not { Status: not ChatSessionStatus.Closed })
            .ToArray();
        if (closedChatIds.Length == 0)
        {
            RefreshAddMenu();
            return;
        }

        var selectedChatId = SelectedWorkspaceTab is { Kind: WorkspaceTabKind.Chat, SessionId: { } selectedId }
            ? selectedId
            : null;
        _initializing = true;
        if (selectedChatId is not null && closedChatIds.Contains(selectedChatId, StringComparer.Ordinal))
        {
            tabView.SelectedItem = _orderTab;
            _shell.SetRoute(KitchenPage.Order, _orderNumber, null);
        }

        foreach (var id in closedChatIds)
        {
            var tab = FindTab($"chat:{id}");
            if (tab is not null)
            {
                tabView.TabItems.Remove(tab);
            }

            _chatPages[id].DisposeEffects();
            _chatPages.Remove(id);
        }

        _initializing = false;
        RefreshAddMenu();
    }

    private Task RequestBoardAsync() =>
        NavigationRequested is { } navigate
            ? navigate(new KitchenRouteRequest(KitchenPage.Board, null))
            : Task.CompletedTask;

    private void OnTabCloseRequested(object? sender, TabViewTabCloseRequestedEventArgs args)
    {
        _tabCloseTask = QueueTabCloseAsync(_tabCloseTask, args.Tab);
    }

    private async Task QueueTabCloseAsync(Task previous, TabViewItem tab)
    {
        try
        {
            await previous;
            await CloseWorkspaceTabAsync(tab);
        }
        catch (Exception ex)
        {
            _terminalLogger.LogError(ex, "A workspace tab could not be closed for order {OrderNumber}.", _orderNumber);
            ActionError = ex.Message;
        }
    }

    private async Task CloseWorkspaceTabAsync(TabViewItem tab)
    {
        if (_disposed
            || !tab.IsClosable
            || !tabView.TabItems.Contains(tab)
            || tab.Tag is not WorkspaceTab workspaceTab)
        {
            return;
        }

        TerminalSurface? terminalSurface = null;
        if (workspaceTab.Kind == WorkspaceTabKind.Terminal)
        {
            if (workspaceTab.SessionId is not { } terminalId
                || !_terminalSurfaces.TryGetValue(terminalId, out var foundSurface))
            {
                ActionError = "The terminal session is unavailable, so its process was not stopped.";
                return;
            }

            ActionError = null;
            var stopped = await foundSurface.Connection.StopAsync();
            if (!stopped.IsSuccess)
            {
                ActionError = KitchenErrorFormatter.Format(stopped.Error!);
                return;
            }

            UpdateTerminalSessionSummary(foundSurface);
            _terminalSurfaces.Remove(terminalId);
            terminalSurface = foundSurface;
            terminalSurface.Control.DetachTransport();
        }

        ChatSessionPage? chatPage = null;
        if (workspaceTab.Kind == WorkspaceTabKind.Chat
            && workspaceTab.SessionId is { } chatId
            && _chatPages.Remove(chatId, out var foundPage))
        {
            chatPage = foundPage;
        }

        var wasSelected = ReferenceEquals(tabView.SelectedItem, tab);
        _initializing = true;
        tabView.TabItems.Remove(tab);
        _initializing = false;
        chatPage?.DisposeEffects();

        if (wasSelected)
        {
            if (SelectedWorkspaceTab is null)
            {
                _initializing = true;
                tabView.SelectedItem = _orderTab;
                _initializing = false;
            }

            await OnTabSelectionChangedAsync();
        }

        if (terminalSurface is not null)
        {
            await terminalSurface.Transport.DisposeAsync();
            RefreshAddMenu();
        }
    }

    private void UpdateTerminalSessionSummary(TerminalSurface surface)
    {
        for (var index = 0; index < _terminalSessions.Count; index++)
        {
            if (_terminalSessions[index].Id != surface.Connection.Id)
            {
                continue;
            }

            var updated = _terminalSessions.ToArray();
            updated[index] = updated[index] with
            {
                State = surface.Connection.State,
                ExitCode = surface.Connection.ExitCode
            };
            _terminalSessions = updated;
            return;
        }
    }

    private Task ForwardNavigationAsync(KitchenRouteRequest request) =>
        NavigationRequested is { } navigate ? navigate(request) : Task.CompletedTask;

    private Task HandleMenuItemClickAsync(object? tag)
    {
        if (tag is not WorkspaceMenuAction action)
        {
            return Task.CompletedTask;
        }

        return action.Kind switch
        {
            WorkspaceMenuActionKind.NewTerminal => StartTerminalAsync(),
            WorkspaceMenuActionKind.NewChat => CreateChatSessionAsync(action.Value),
            WorkspaceMenuActionKind.OpenChat => OpenChatSessionAsync(action.Value),
            WorkspaceMenuActionKind.OpenTerminal => ConnectTerminalAsync(action.Value),
            WorkspaceMenuActionKind.Settings => ForwardNavigationAsync(
                new KitchenRouteRequest(KitchenPage.Settings, null)),
            _ => Task.CompletedTask
        };
    }

    private void RefreshAddMenu()
    {
        addMenu.Items.Clear();
        if (!IsOrderActive)
        {
            return;
        }

        AddMenuItem("New terminal", "WorkspaceNewTerminal", new(WorkspaceMenuActionKind.NewTerminal, ""));

        if (_chat.Profiles.Count > 0)
        {
            addMenu.Items.Add(new MenuFlyoutSeparator());
            foreach (var profile in _chat.Profiles)
            {
                AddMenuItem(
                    $"New chat · {profile.DisplayName}",
                    $"WorkspaceNewChat_{AutomationToken(profile.Id)}",
                    new(WorkspaceMenuActionKind.NewChat, profile.Id));
            }
        }
        else
        {
            addMenu.Items.Add(new MenuFlyoutSeparator());
            AddMenuItem(
                "Configure agent profiles in Settings",
                "WorkspaceConfigureProfiles",
                new(WorkspaceMenuActionKind.Settings, ""));
        }

        var openChatIds = _chatPages.Keys.ToHashSet(StringComparer.Ordinal);
        var restorableChats = _chat.Sessions
            .Where(session => session.Status != ChatSessionStatus.Closed && !openChatIds.Contains(session.Id))
            .ToArray();
        if (restorableChats.Length > 0)
        {
            addMenu.Items.Add(new MenuFlyoutSeparator());
            foreach (var session in restorableChats)
            {
                AddMenuItem(
                    $"Open chat · {session.Title}",
                    $"WorkspaceOpenChat_{AutomationToken(session.Id)}",
                    new(WorkspaceMenuActionKind.OpenChat, session.Id));
            }
        }

        var openTerminalIds = _terminalSurfaces.Keys.ToHashSet(StringComparer.Ordinal);
        var availableTerminals = _terminalSessions.Where(session => !openTerminalIds.Contains(session.Id)).ToArray();
        if (availableTerminals.Length > 0)
        {
            addMenu.Items.Add(new MenuFlyoutSeparator());
            foreach (var session in availableTerminals)
            {
                AddMenuItem(
                    $"{session.Title} · {session.State}",
                    $"WorkspaceOpenTerminal_{AutomationToken(session.Id)}",
                    new(WorkspaceMenuActionKind.OpenTerminal, session.Id));
            }
        }
    }

    private void AddMenuItem(string text, string automationId, WorkspaceMenuAction action)
    {
        var item = new MenuFlyoutItem
        {
            Text = text,
            Tag = action
        };
        AutomationProperties.SetAutomationId(item, automationId);
        item.Click += OnMenuItemClick;
        addMenu.Items.Add(item);
    }

    private void OnMenuItemClick(object sender, RoutedEventArgs e)
    {
        var tag = (sender as MenuFlyoutItem)?.Tag;
        lock (_menuActionLock)
        {
            _menuActionTask = QueueMenuActionAsync(_menuActionTask, tag);
        }
    }

    private readonly object _menuActionLock = new();
    private Task _menuActionTask = Task.CompletedTask;

    private async Task QueueMenuActionAsync(Task previous, object? tag)
    {
        try
        {
            await previous;
            await HandleMenuItemClickAsync(tag);
        }
        catch (Exception ex)
        {
            ActionError = ex.Message;
        }
    }

    private static string AutomationToken(string value) =>
        string.Concat(value.Select(character => char.IsLetterOrDigit(character) ? character : '_'));

    private TabViewItem? FindTab(string id) =>
        tabView.TabItems.OfType<TabViewItem>()
            .FirstOrDefault(item => item.Tag is WorkspaceTab tab && tab.Id == id);

    private TabViewItem CreateTab(
        string id,
        string title,
        UIElement content,
        WorkspaceTabKind kind,
        bool isClosable,
        string? sessionId)
    {
        var item = new WorkspaceTabViewItem
        {
            Header = title,
            Content = content,
            IsClosable = isClosable,
            Tag = new WorkspaceTab(id, kind, sessionId)
        };
        AutomationProperties.SetAutomationId(item, $"WorkspaceTab_{AutomationToken(id)}");
        AutomationProperties.SetName(item, title);
        return item;
    }

    private async Task RemoveNonOrderTabsAsync()
    {
        var terminalSurfaces = _terminalSurfaces.Values.ToArray();
        _terminalSurfaces.Clear();
        foreach (var surface in terminalSurfaces)
        {
            surface.Control.DetachTransport();
        }

        _initializing = true;
        tabView.SelectedItem = _orderTab;
        foreach (var tab in tabView.TabItems.OfType<TabViewItem>().Where(item => !ReferenceEquals(item, _orderTab)).ToArray())
        {
            tabView.TabItems.Remove(tab);
        }

        foreach (var page in _chatPages.Values)
        {
            page.DisposeEffects();
        }

        _chatPages.Clear();
        foreach (var surface in terminalSurfaces)
        {
            await surface.Transport.DisposeAsync();
        }

        _initializing = false;
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        tabView.TabCloseRequested -= OnTabCloseRequested;
        await AwaitTerminalStartAsync();
        await _menuActionTask;
        await _tabCloseTask;
        await RemoveNonOrderTabsAsync();
        _chat.SessionsChanged -= OnChatSessionsChanged;
        _orderPage.NavigationRequested -= ForwardNavigationAsync;
        _orderPage.DisposeEffects();
        DisposeEffects();
    }

    private sealed record WorkspaceTab(string Id, WorkspaceTabKind Kind, string? SessionId);

    private sealed record TerminalSurface(
        ITerminalSessionConnection Connection,
        OrderTerminalTransport Transport,
        TerminalControl Control,
        TabViewItem Tab,
        string Title);

    private sealed record WorkspaceMenuAction(WorkspaceMenuActionKind Kind, string Value);

    private sealed class WorkspaceTabViewItem : TabViewItem
    {
        protected override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            if (GetTemplateChild("CloseButton") is Button closeButton)
            {
                ToolTipService.SetToolTip(closeButton, null);
            }
        }
    }

    private enum WorkspaceTabKind
    {
        Order,
        Terminal,
        Chat
    }

    private enum WorkspaceMenuActionKind
    {
        NewTerminal,
        NewChat,
        OpenChat,
        OpenTerminal,
        Settings
    }
}
