using CodeKitchen.FE;
using CodeKitchen.FE.State;
using CodeKitchen.FE.Pages.Board;
using CodeKitchen.FE.Pages.Benches;
using CodeKitchen.FE.Pages.Logbook;
using CodeKitchen.FE.Pages.Order;
using CodeKitchen.FE.Pages.Settings;
using CodeKitchen.FE.Features.Terminals;

namespace CodeKitchen.FE.Pages;

[QuickMarkup("""
    <root>
        navView = <NavigationView HorizontalAlignment=Stretch VerticalAlignment=Stretch
                                  PaneTitle=`Shell.KitchenName ?? "Kitchen"` PaneDisplayMode=Auto
                                  IsSettingsVisible=false IsBackButtonVisible=Collapsed
                                  AutomationProperties.AutomationId="KitchenNavigation"
                                  @SelectionChanged+=`await OnNavigationSelectionChangedAsync()`>
            <.MenuItems>
            <NavigationViewItem Content="Order Board" Tag=`KitchenPage.Board`
                                Icon=`new SymbolIcon { Symbol = Symbol.View }`
                                AutomationProperties.AutomationId="NavBoard" />
            <NavigationViewItem Content="Logbook" Tag=`KitchenPage.Logbook`
                                Icon=`new SymbolIcon { Symbol = Symbol.Library }`
                                AutomationProperties.AutomationId="NavLogbook" />
            <NavigationViewItem Content="Benches" Tag=`KitchenPage.Benches`
                                Icon=`new SymbolIcon { Symbol = Symbol.Folder }`
                                AutomationProperties.AutomationId="NavBenches" />
            <NavigationViewItem Content="Settings" Tag=`KitchenPage.Settings`
                                Icon=`new SymbolIcon { Symbol = Symbol.Setting }`
                                AutomationProperties.AutomationId="NavSettings" />
            </.MenuItems>
            <.FooterMenuItems>
            <NavigationViewItem Content="New window" Tag="NewWindow"
                                Icon=`new SymbolIcon { Symbol = Symbol.Add }`
                                AutomationProperties.AutomationId="NavNewWindow" />
            <NavigationViewItem Content="Close kitchen" Tag="CloseKitchen"
                                Icon=`new SymbolIcon { Symbol = Symbol.Cancel }`
                                AutomationProperties.AutomationId="NavCloseKitchen" />
            </.FooterMenuItems>
            <Grid RowDefinitions=<>
                <RowDefinition />
                <RowDefinition Height=Auto />
                <RowDefinition Height=Auto />
            </>>
                <ScrollViewer Grid.Row=0 Padding=`KitchenMetrics.PageInsets`
                              Visibility=`Vis(Shell.CurrentPage != KitchenPage.Order)` VerticalScrollMode=Auto
                              VerticalScrollBarVisibility=Auto HorizontalScrollMode=Disabled
                              HorizontalScrollBarVisibility=Disabled>
                    scrollContentHost = <ContentControl HorizontalContentAlignment=Stretch />
                </ScrollViewer>
                workspaceContentHost = <Grid Grid.Row=0 HorizontalAlignment=Stretch VerticalAlignment=Stretch
                                             Visibility=`Vis(Shell.CurrentPage == KitchenPage.Order)` />
                <Border Grid.Row=1 Margin=`new Thickness(KitchenMetrics.PageInset,0,KitchenMetrics.PageInset,0)`
                        Visibility=`Vis(feed.IsRunning || feed.ErrorMessage is not null)`>
                    <OperationFeedBanner IsRunning=`feed.IsRunning` CurrentLabel=`feed.CurrentLabel`
                                         ErrorMessage=`feed.ErrorMessage` LogTail=`feed.LogTail`
                                         ShowLog=`feed.ShowLog`
                                         LogToggleRequested+=`ToggleOperationLog` />
                </Border>
                <Border Grid.Row=2 Margin=`new Thickness(KitchenMetrics.PageInset,0,KitchenMetrics.PageInset,0)`
                        Visibility=`Vis(toasts.LatestMessage is not null)`>
                    <ToastBanner Message=`toasts.LatestMessage` />
                </Border>
            </Grid>
        </NavigationView>
    </root>
    """)]
public sealed partial class KitchenShell : IQuickMarkupComponent<UIElement>, IAsyncDisposable
{
    private KitchenShellState Shell = null!;
    private KitchenSetupState setupState = null!;
    private OrderBoardState boardState = null!;
    private OrderDetailsState orderState = null!;
    private OrderChatState orderChatState = null!;
    private IOrderTerminalApi terminalApi = null!;
    private ILogger<OrderTerminalTransport> terminalLogger = null!;
    private BenchesState benchesState = null!;
    private LogbookState logbookState = null!;
    private SettingsState settingsState = null!;
    private OperationFeedState feed = null!;
    private WindowDialogService dialogs = null!;
    private ToastsState toasts = null!;

    private readonly Dictionary<long, OrderWorkspacePage> _workspacePages = [];
    private readonly HashSet<OrderWorkspacePage> _attachedWorkspaces = [];
    private IQuickMarkupComponent<UIElement>? _activePage;
    private readonly SemaphoreSlim _navigationGate = new(1, 1);
    private readonly object _activationLock = new();
    private CancellationTokenSource? _activationCts;
    private bool _disposed;
    private bool _updatingNavigationSelection;
    private KitchenTheme theme = KitchenTheme.Global;

    public event Func<Task>? CloseKitchenRequested;

    public event Func<Task>? NewWindowRequested;

    [QuickMarkupConstructor]
    private void Ctor(
        KitchenShellState shell,
        KitchenSetupState setup,
        OrderBoardState board,
        OrderDetailsState order,
        OrderChatState orderChat,
        IOrderTerminalApi terminals,
        ILogger<OrderTerminalTransport> transportLogger,
        BenchesState benches,
        LogbookState logbook,
        SettingsState settings,
        OperationFeedState operationFeed,
        WindowDialogService windowDialogs,
        ToastsState toastState)
    {
        Shell = shell;
        setupState = setup;
        boardState = board;
        orderState = order;
        orderChatState = orderChat;
        terminalApi = terminals;
        terminalLogger = transportLogger;
        benchesState = benches;
        logbookState = logbook;
        settingsState = settings;
        feed = operationFeed;
        dialogs = windowDialogs;
        toasts = toastState;
        Init(
            shell,
            setup,
            board,
            order,
            orderChat,
            terminals,
            transportLogger,
            benches,
            logbook,
            settings,
            operationFeed,
            windowDialogs,
            toastState);
    }

    private static Visibility Vis(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;

    private Task ToggleOperationLog()
    {
        feed.ShowLog = !feed.ShowLog;
        return Task.CompletedTask;
    }

    public Task ActivateCurrentPageAsync() =>
        NavigateAsync(Shell.CurrentPage, Shell.SelectedOrderNumber, Shell.SelectedChatSessionId);

    public async Task OnOrderChangedAsync(OrderChanged changed)
    {
        if (changed.Change == OrderChange.Finished
            && _workspacePages.TryGetValue(changed.OrderNumber, out var workspace))
        {
            await workspace.OnOrderFinishedAsync();
        }
    }

    public Task AwaitPendingTerminalStartsAsync() =>
        Task.WhenAll(_workspacePages.Values.Select(workspace => workspace.AwaitTerminalStartAsync()));

    private async Task NavigateFromPageAsync(KitchenRouteRequest request) =>
        await NavigateAsync(request.Page, request.OrderNumber, request.ChatSessionId);

    private Task NavigateAsync(KitchenPage page, long? orderNumber) =>
        NavigateAsync(page, orderNumber, null);

    private async Task NavigateAsync(KitchenPage page, long? orderNumber, string? chatSessionId)
    {
        CancellationTokenSource activation;
        lock (_activationLock)
        {
            if (_disposed)
            {
                return;
            }

            _activationCts?.Cancel();
            activation = new CancellationTokenSource();
            _activationCts = activation;
        }

        var redirectToSetup = false;
        await _navigationGate.WaitAsync();
        try
        {
            if (activation.IsCancellationRequested)
            {
                return;
            }

            var selectedOrder = page == KitchenPage.Order ? orderNumber : null;
            Shell.SetRoute(page, selectedOrder, page == KitchenPage.Order ? chatSessionId : null);
            DisposeActivePage();
            _activePage = page == KitchenPage.Order
                ? GetWorkspacePage(selectedOrder ?? throw new InvalidOperationException("An order number is required."))
                : CreatePage(page);
            AttachActivePage();
            var pageContent = _activePage.MarkupNode;
            if (_activePage is OrderWorkspacePage activeWorkspace)
            {
                if (_attachedWorkspaces.Add(activeWorkspace))
                {
                    workspaceContentHost.Children.Add(activeWorkspace.MarkupNode);
                }

                foreach (var workspace in _workspacePages.Values)
                {
                    workspace.MarkupNode.Visibility = ReferenceEquals(workspace, activeWorkspace)
                        ? Visibility.Visible
                        : Visibility.Collapsed;
                }

                workspaceContentHost.Visibility = Visibility.Visible;
                scrollContentHost.Content = null;
            }
            else
            {
                workspaceContentHost.Visibility = Visibility.Collapsed;
                scrollContentHost.Content = pageContent;
            }
            SelectNavigationItem(page);
            try
            {
                await ActivatePageAsync(page, activation.Token);
            }
            catch (OperationCanceledException) when (activation.IsCancellationRequested)
            {
            }

            redirectToSetup = page != KitchenPage.Setup && PageRequiresSetup(page);
        }
        finally
        {
            lock (_activationLock)
            {
                if (ReferenceEquals(_activationCts, activation))
                {
                    _activationCts = null;
                }
            }

            activation.Dispose();
            _navigationGate.Release();
        }

        if (redirectToSetup && !activation.IsCancellationRequested)
        {
            await NavigateAsync(KitchenPage.Setup, null);
        }
    }

    private IQuickMarkupComponent<UIElement> CreatePage(KitchenPage page) => page switch
    {
        KitchenPage.Setup => new KitchenSetupPage(setupState, toasts),
        KitchenPage.Benches => new BenchesPage(benchesState, dialogs, toasts),
        KitchenPage.Logbook => new LogbookPage(logbookState),
        KitchenPage.Settings => new SettingsPage(settingsState, dialogs, toasts),
        KitchenPage.Board => new OrderBoardPage(boardState, dialogs, toasts),
        _ => new OrderBoardPage(boardState, dialogs, toasts)
    };

    private OrderWorkspacePage GetWorkspacePage(long orderNumber)
    {
        if (_workspacePages.TryGetValue(orderNumber, out var existing))
        {
            return existing;
        }

        var page = new OrderWorkspacePage(
            orderNumber,
            orderState,
            orderChatState,
            terminalApi,
            Shell,
            dialogs,
            toasts,
            terminalLogger);
        page.NavigationRequested += NavigateFromPageAsync;
        _workspacePages.Add(orderNumber, page);
        return page;
    }

    private Task ActivatePageAsync(KitchenPage page, CancellationToken ct) => _activePage switch
    {
        KitchenSetupPage setupPage => setupPage.ActivateAsync(ct),
        OrderWorkspacePage workspacePage => workspacePage.ActivateAsync(ct),
        BenchesPage benchesPage => benchesPage.ActivateAsync(ct),
        LogbookPage logbookPage => logbookPage.ActivateAsync(ct),
        SettingsPage settingsPage => settingsPage.ActivateAsync(ct),
        OrderBoardPage boardPage => boardPage.ActivateAsync(ct),
        _ => Task.CompletedTask
    };

    private bool PageRequiresSetup(KitchenPage page) => page switch
    {
        KitchenPage.Board => boardState.SetupRequired,
        KitchenPage.Order => orderState.SetupRequired,
        KitchenPage.Benches => benchesState.SetupRequired,
        KitchenPage.Logbook => logbookState.SetupRequired,
        _ => false
    };

    private async Task OnNavigationSelectionChangedAsync()
    {
        if (_updatingNavigationSelection || navView.SelectedItem is not NavigationViewItem item)
        {
            return;
        }

        if (item.Tag is string tag && tag == "CloseKitchen")
        {
            await RequestCloseKitchen();
            return;
        }

        if (item.Tag is string action && action == "NewWindow")
        {
            try
            {
                await RequestNewWindow();
            }
            finally
            {
                SelectNavigationItem(Shell.CurrentPage);
            }

            return;
        }

        if (item.Tag is KitchenPage page)
        {
            await NavigateAsync(page, null);
        }
    }

    private void SelectNavigationItem(KitchenPage page)
    {
        var selectedItem = page == KitchenPage.Setup
            ? null
            : navView.MenuItems
                .OfType<NavigationViewItem>()
                .FirstOrDefault(item => item.Tag is KitchenPage itemPage && itemPage == page);
        if (ReferenceEquals(navView.SelectedItem, selectedItem))
        {
            return;
        }

        _updatingNavigationSelection = true;
        try
        {
            navView.SelectedItem = selectedItem;
        }
        finally
        {
            _updatingNavigationSelection = false;
        }
    }

    private void DisposeActivePage()
    {
        switch (_activePage)
        {
            case OrderBoardPage page:
                page.NavigationRequested -= NavigateFromPageAsync;
                page.DisposeEffects();
                break;
            case OrderWorkspacePage:
                break;
            case BenchesPage page:
                page.NavigationRequested -= NavigateFromPageAsync;
                page.DisposeEffects();
                break;
            case LogbookPage page:
                page.NavigationRequested -= NavigateFromPageAsync;
                page.DisposeEffects();
                break;
            case KitchenSetupPage page:
                page.NavigationRequested -= NavigateFromPageAsync;
                page.DisposeEffects();
                break;
            case SettingsPage page:
                page.DisposeEffects();
                break;
        }

        _activePage = null;
    }

    private void AttachActivePage()
    {
        switch (_activePage)
        {
            case OrderBoardPage page:
                page.NavigationRequested += NavigateFromPageAsync;
                break;
            case BenchesPage page:
                page.NavigationRequested += NavigateFromPageAsync;
                break;
            case LogbookPage page:
                page.NavigationRequested += NavigateFromPageAsync;
                break;
            case KitchenSetupPage page:
                page.NavigationRequested += NavigateFromPageAsync;
                break;
        }
    }

    private async Task RequestCloseKitchen()
    {
        if (CloseKitchenRequested is { } closeKitchen)
        {
            await closeKitchen();
        }
    }

    private Task RequestNewWindow() =>
        NewWindowRequested?.Invoke() ?? Task.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        lock (_activationLock)
        {
            _disposed = true;
            _activationCts?.Cancel();
        }

        await _navigationGate.WaitAsync();
        try
        {
            DisposeActivePage();
            foreach (var workspace in _workspacePages.Values)
            {
                workspace.NavigationRequested -= NavigateFromPageAsync;
                await workspace.DisposeAsync();
            }

            _workspacePages.Clear();
            DisposeEffects();
        }
        finally
        {
            _navigationGate.Release();
            _navigationGate.Dispose();
        }
    }
}
