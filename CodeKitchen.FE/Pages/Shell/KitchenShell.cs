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
        <Grid ColumnDefinitions=<>
            <ColumnDefinition Width=Auto />
            <ColumnDefinition />
        </>>
            <Border Grid.Column=0 BorderBrush=`divider` BorderThickness=`new Thickness(0,0,1,0)`>
                <StackPanel Spacing=4 Padding=16 MinWidth=200>
                    <TextBlock Margin=`new Thickness(0,0,0,16)` Text=`Shell.KitchenName` FontSize=20 FontWeight=`FontWeights.SemiBold` />
                    <Button Content="Order Board" HorizontalAlignment=Stretch HorizontalContentAlignment=Left
                            AutomationProperties.AutomationId="NavBoard" Margin=`new Thickness(0,0,0,4)`
                            @Click+=`ShowBoard()` />
                    <Button Content="Logbook" HorizontalAlignment=Stretch HorizontalContentAlignment=Left
                            AutomationProperties.AutomationId="NavLogbook"
                            @Click+=`ShowLogbook()` />
                    <Button Content="Benches" HorizontalAlignment=Stretch HorizontalContentAlignment=Left
                            AutomationProperties.AutomationId="NavBenches"
                            @Click+=`ShowBenches()` />
                    <Button Content="Settings" HorizontalAlignment=Stretch HorizontalContentAlignment=Left
                            AutomationProperties.AutomationId="NavSettings"
                            @Click+=`ShowSettings()` />
                    <Button Content="Close kitchen" HorizontalAlignment=Stretch HorizontalContentAlignment=Left
                            AutomationProperties.AutomationId="NavCloseKitchen" Margin=`new Thickness(0,16,0,0)`
                            @Click+=`await RequestCloseKitchen()` />
                </StackPanel>
            </Border>
            <Grid Grid.Column=1 MinWidth=640 RowDefinitions=<>
                <RowDefinition />
                <RowDefinition Height=Auto />
                <RowDefinition Height=Auto />
            </>>
                <ScrollViewer Grid.Row=0 Padding=24 VerticalScrollMode=Auto
                              VerticalScrollBarVisibility=Auto HorizontalScrollMode=Disabled
                              HorizontalScrollBarVisibility=Disabled>
                    contentHost = <ContentControl HorizontalContentAlignment=Stretch />
                </ScrollViewer>
                <Border Grid.Row=1 Visibility=`Vis(feed.IsRunning)` Background=`bannerBrush` CornerRadius=8 Padding=16 Margin=`new Thickness(24,0,24,8)`>
                    <StackPanel Orientation=Horizontal Spacing=12>
                        <ProgressRing Width=20 Height=20 IsActive=true />
                        <TextBlock Text=`feed.CurrentLabel` VerticalAlignment=Center />
                    </StackPanel>
                </Border>
                <Border Grid.Row=2 Visibility=`Vis(feed.ErrorMessage is not null)` Background=`errorBannerBrush` CornerRadius=8 Padding=16 Margin=`new Thickness(24,0,24,8)`>
                    <StackPanel Spacing=4>
                        <TextBlock Text=`feed.ErrorMessage` TextWrapping=Wrap />
                        <Button Content=`feed.ShowLog ? "Hide log" : "Show log"` AutomationProperties.AutomationId="OperationLogToggle"
                                HorizontalAlignment=Left
                                @Click+=`feed.ShowLog = !feed.ShowLog` />
                        <TextBox Visibility=`Vis(feed.ShowLog && feed.LogTail is not null)` Text=`feed.LogTail`
                                 AcceptsReturn=true IsReadOnly=true MinHeight=120 />
                    </StackPanel>
                </Border>
            </Grid>
        </Grid>
    </root>
    """)]
public sealed partial class KitchenShell : IQuickMarkupComponent<UIElement>, IDisposable
{
    private KitchenShellState Shell = null!;
    private KitchenSetupState setupState = null!;
    private OrderBoardState boardState = null!;
    private OrderDetailsState orderState = null!;
    private BenchesState benchesState = null!;
    private LogbookState logbookState = null!;
    private SettingsState settingsState = null!;
    private OperationFeedState feed = null!;
    private WindowDialogService dialogs = null!;

    private UIElement? _boardPage;
    private UIElement? _orderPage;
    private UIElement? _benchesPage;
    private UIElement? _logbookPage;
    private UIElement? _settingsPage;
    private UIElement? _setupPage;

    private Brush divider => (Brush)global::Microsoft.UI.Xaml.Application.Current.Resources["DividerStrokeColorDefaultBrush"];
    private Brush bannerBrush => (Brush)global::Microsoft.UI.Xaml.Application.Current.Resources["SystemFillColorAttentionBackgroundBrush"];
    private Brush errorBannerBrush => (Brush)global::Microsoft.UI.Xaml.Application.Current.Resources["SystemFillColorCriticalBackgroundBrush"];

    public event Func<Task>? CloseKitchenRequested;

    [QuickMarkupConstructor]
    private void Ctor(
        KitchenShellState shell,
        KitchenSetupState setup,
        OrderBoardState board,
        OrderDetailsState order,
        BenchesState benches,
        LogbookState logbook,
        SettingsState settings,
        OperationFeedState operationFeed,
        WindowDialogService windowDialogs)
    {
        Shell = shell;
        setupState = setup;
        boardState = board;
        orderState = order;
        benchesState = benches;
        logbookState = logbook;
        settingsState = settings;
        feed = operationFeed;
        dialogs = windowDialogs;
        Init(shell, setup, board, order, benches, logbook, settings, operationFeed, windowDialogs);

        _boardPage = new OrderBoardPage(boardState, dialogs).MarkupNode;
        _orderPage = new OrderPage(orderState, Shell, dialogs).MarkupNode;
        _benchesPage = new BenchesPage(benchesState, dialogs).MarkupNode;
        _logbookPage = new LogbookPage(logbookState, Shell).MarkupNode;
        _settingsPage = new SettingsPage(settingsState).MarkupNode;
        _setupPage = new KitchenSetupPage(setupState).MarkupNode;
        Shell.NavigationChanged += ShowPage;
        ShowPage(Shell.CurrentPage);
    }

    private static Visibility Vis(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;

    private void ShowPage(KitchenPage page)
    {
        contentHost.Content = page switch
        {
            KitchenPage.Setup => _setupPage,
            KitchenPage.Order => _orderPage,
            KitchenPage.Benches => _benchesPage,
            KitchenPage.Logbook => _logbookPage,
            KitchenPage.Settings => _settingsPage,
            _ => _boardPage
        };
    }

    private void ShowBoard()
    {
        Shell.Navigate(KitchenPage.Board);
    }

    private void ShowLogbook()
    {
        Shell.Navigate(KitchenPage.Logbook);
    }

    private void ShowBenches()
    {
        Shell.Navigate(KitchenPage.Benches);
    }

    private void ShowSettings()
    {
        Shell.Navigate(KitchenPage.Settings);
    }

    private async Task RequestCloseKitchen()
    {
        if (CloseKitchenRequested is { } closeKitchen)
        {
            await closeKitchen();
        }
    }

    public void Dispose() => Shell.NavigationChanged -= ShowPage;
}
