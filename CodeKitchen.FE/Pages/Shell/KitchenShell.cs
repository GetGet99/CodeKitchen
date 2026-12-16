using CodeKitchen.FE;
using CodeKitchen.FE.State;
using CodeKitchen.FE.Pages.Board;
using CodeKitchen.FE.Pages.Benches;
using CodeKitchen.FE.Pages.Logbook;
using CodeKitchen.FE.Pages.Order;
using CodeKitchen.FE.Pages.Settings;

namespace CodeKitchen.FE.Pages;

[QuickMarkup("""
    <root>
        navView = <NavigationView PaneTitle=`Shell.KitchenName ?? "Kitchen"` PaneDisplayMode=Auto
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
            <NavigationViewItem Content="Close kitchen" Tag="CloseKitchen"
                                Icon=`new SymbolIcon { Symbol = Symbol.Cancel }`
                                AutomationProperties.AutomationId="NavCloseKitchen" />
            </.FooterMenuItems>
            <Grid RowDefinitions=<>
                <RowDefinition />
                <RowDefinition Height=Auto />
                <RowDefinition Height=Auto />
                <RowDefinition Height=Auto />
            </>>
                <ScrollViewer Grid.Row=0 Padding=`KitchenMetrics.PageInsets`
                              Visibility=`Vis(Shell.CurrentPage != KitchenPage.ChatSession)` VerticalScrollMode=Auto
                              VerticalScrollBarVisibility=Auto HorizontalScrollMode=Disabled
                              HorizontalScrollBarVisibility=Disabled>
                    scrollContentHost = <ContentControl HorizontalContentAlignment=Stretch />
                </ScrollViewer>
                <Border Grid.Row=0 Padding=`KitchenMetrics.PageInsets`
                        Visibility=`Vis(Shell.CurrentPage == KitchenPage.ChatSession)`>
                    chatContentHost = <ContentControl HorizontalContentAlignment=Stretch
                                                      VerticalContentAlignment=Stretch />
                </Border>
                <Border Grid.Row=1 Visibility=`Vis(feed.IsRunning)` Background=`theme.AttentionSurface.Value`
                        CornerRadius=`KitchenMetrics.InformationCornerRadius` Padding=`KitchenMetrics.CardInsets`
                        Margin=`new Thickness(KitchenMetrics.PageInset,0,KitchenMetrics.PageInset,KitchenMetrics.CompactGap)`>
                    <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.ControlGap`>
                        <ProgressRing Width=`KitchenMetrics.ProgressIndicatorSize`
                                      Height=`KitchenMetrics.ProgressIndicatorSize` IsActive=true />
                        <TextBlock Text=`feed.CurrentLabel` VerticalAlignment=Center />
                    </StackPanel>
                </Border>
            <Border Grid.Row=2 Visibility=`Vis(feed.ErrorMessage is not null)` Background=`theme.CriticalSurface.Value`
                        CornerRadius=`KitchenMetrics.InformationCornerRadius` Padding=`KitchenMetrics.CardInsets`
                        Margin=`new Thickness(KitchenMetrics.PageInset,0,KitchenMetrics.PageInset,KitchenMetrics.CompactGap)`>
                    <StackPanel Spacing=`KitchenMetrics.InlineGap`>
                        <TextBlock Text=`feed.ErrorMessage` TextWrapping=Wrap />
                        <Button Content=`feed.ShowLog ? "Hide log" : "Show log"` AutomationProperties.AutomationId="OperationLogToggle"
                                HorizontalAlignment=Left
                                @Click+=`feed.ShowLog = !feed.ShowLog` />
                        <TextBox Visibility=`Vis(feed.ShowLog && feed.LogTail is not null)` Text=`feed.LogTail`
                                 AcceptsReturn=true IsReadOnly=true MinHeight=120 />
                    </StackPanel>
                </Border>
                <Border Grid.Row=3 Visibility=`Vis(toasts.LatestMessage is not null)`
                        Background=`theme.InformationSurface.Value`
                        BorderBrush=`theme.InformationStroke.Value` BorderThickness=1
                        CornerRadius=`KitchenMetrics.InformationCornerRadius` Padding=`KitchenMetrics.CardInsets`
                        Margin=`new Thickness(KitchenMetrics.PageInset,0,KitchenMetrics.PageInset,KitchenMetrics.CompactGap)`
                        AutomationProperties.LiveSetting=Polite>
                    <TextBlock Text=`toasts.LatestMessage` AutomationProperties.LiveSetting=Polite
                               AutomationProperties.Name=`toasts.LatestMessage` TextWrapping=Wrap />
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
    private BenchesState benchesState = null!;
    private LogbookState logbookState = null!;
    private SettingsState settingsState = null!;
    private OperationFeedState feed = null!;
    private WindowDialogService dialogs = null!;
    private ToastsState toasts = null!;

    private IQuickMarkupComponent<UIElement>? _activePage;
    private readonly SemaphoreSlim _navigationGate = new(1, 1);
    private readonly object _activationLock = new();
    private CancellationTokenSource? _activationCts;
    private bool _disposed;
    private bool _updatingNavigationSelection;
    private KitchenTheme theme = KitchenTheme.Global;

    public event Func<Task>? CloseKitchenRequested;

    [QuickMarkupConstructor]
    private void Ctor(
        KitchenShellState shell,
        KitchenSetupState setup,
        OrderBoardState board,
        OrderDetailsState order,
        OrderChatState orderChat,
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
        benchesState = benches;
        logbookState = logbook;
        settingsState = settings;
        feed = operationFeed;
        dialogs = windowDialogs;
        toasts = toastState;
        Init(shell, setup, board, order, orderChat, benches, logbook, settings, operationFeed, windowDialogs, toastState);
    }

    private static Visibility Vis(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;

    public async Task ActivateCurrentPageAsync() =>
        await NavigateAsync(Shell.CurrentPage, Shell.SelectedOrderNumber, Shell.SelectedChatSessionId);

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

            Shell.SetRoute(
                page,
                page is KitchenPage.Order or KitchenPage.ChatSession ? orderNumber : null,
                page == KitchenPage.ChatSession ? chatSessionId : null);
            DisposeActivePage();
            _activePage = CreatePage(page);
            AttachActivePage();
            var pageContent = _activePage.MarkupNode;
            scrollContentHost.Content = _activePage is ChatSessionPage ? null : pageContent;
            chatContentHost.Content = _activePage is ChatSessionPage ? pageContent : null;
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
        KitchenPage.Order => new OrderPage(orderState, orderChatState, Shell, dialogs, toasts),
        KitchenPage.ChatSession => new ChatSessionPage(orderState, orderChatState, Shell),
        KitchenPage.Benches => new BenchesPage(benchesState, dialogs, toasts),
        KitchenPage.Logbook => new LogbookPage(logbookState),
        KitchenPage.Settings => new SettingsPage(settingsState, dialogs, toasts),
        KitchenPage.Board => new OrderBoardPage(boardState, dialogs, toasts),
        _ => new OrderBoardPage(boardState, dialogs, toasts)
    };

    private Task ActivatePageAsync(KitchenPage page, CancellationToken ct) => _activePage switch
    {
        KitchenSetupPage setupPage => setupPage.ActivateAsync(ct),
        OrderPage orderPage => orderPage.ActivateAsync(ct),
        ChatSessionPage chatSessionPage => chatSessionPage.ActivateAsync(ct),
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
        KitchenPage.ChatSession => orderState.SetupRequired,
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
                break;
            case OrderPage page:
                page.NavigationRequested -= NavigateFromPageAsync;
                break;
            case ChatSessionPage page:
                page.NavigationRequested -= NavigateFromPageAsync;
                break;
            case BenchesPage page:
                page.NavigationRequested -= NavigateFromPageAsync;
                break;
            case LogbookPage page:
                page.NavigationRequested -= NavigateFromPageAsync;
                break;
            case KitchenSetupPage page:
                page.NavigationRequested -= NavigateFromPageAsync;
                break;
        }

        _activePage?.DisposeEffects();
        _activePage = null;
    }

    private void AttachActivePage()
    {
        switch (_activePage)
        {
            case OrderBoardPage page:
                page.NavigationRequested += NavigateFromPageAsync;
                break;
            case OrderPage page:
                page.NavigationRequested += NavigateFromPageAsync;
                break;
            case ChatSessionPage page:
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
            DisposeEffects();
        }
        finally
        {
            _navigationGate.Release();
            _navigationGate.Dispose();
        }
    }
}
