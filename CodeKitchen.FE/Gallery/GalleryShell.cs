using CodeKitchen.FE.Gallery.Sections;
using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Gallery;

[QuickMarkup("""
    <root>
        navView = <NavigationView PaneTitle="Gallery" PaneDisplayMode=Auto
                                  IsSettingsVisible=false IsBackButtonVisible=Collapsed
                                  AutomationProperties.AutomationId="GalleryNavigation"
                                  @SelectionChanged+=`OnNavigationSelectionChangedAsync()`>
            <.MenuItems>
            <NavigationViewItem Content="Overview" Tag=`GallerySectionId.Overview`
                                Icon=`new SymbolIcon { Symbol = Symbol.Home }`
                                AutomationProperties.AutomationId="GalleryNavOverview" />
            <NavigationViewItem Content="Foundations" Tag=`GallerySectionId.Foundations`
                                Icon=`new SymbolIcon { Symbol = Symbol.Bullets }`
                                AutomationProperties.AutomationId="GalleryNavFoundations" />
            <NavigationViewItem Content="Shared" Tag=`GallerySectionId.Shared`
                                Icon=`new SymbolIcon { Symbol = Symbol.Library }`
                                AutomationProperties.AutomationId="GalleryNavShared" />
            <NavigationViewItem Content="Controls" Tag=`GallerySectionId.Controls`
                                Icon=`new SymbolIcon { Symbol = Symbol.Setting }`
                                AutomationProperties.AutomationId="GalleryNavControls" />
            <NavigationViewItem Content="Orders" Tag=`GallerySectionId.Orders`
                                Icon=`new SymbolIcon { Symbol = Symbol.View }`
                                AutomationProperties.AutomationId="GalleryNavOrders" />
            <NavigationViewItem Content="Benches" Tag=`GallerySectionId.Benches`
                                Icon=`new SymbolIcon { Symbol = Symbol.Folder }`
                                AutomationProperties.AutomationId="GalleryNavBenches" />
            <NavigationViewItem Content="Chat" Tag=`GallerySectionId.Chat`
                                Icon=`new SymbolIcon { Symbol = Symbol.Message }`
                                AutomationProperties.AutomationId="GalleryNavChat" />
            <NavigationViewItem Content="Terminals" Tag=`GallerySectionId.Terminals`
                                Icon=`new SymbolIcon { Symbol = Symbol.Keyboard }`
                                AutomationProperties.AutomationId="GalleryNavTerminals" />
            <NavigationViewItem Content="Forms" Tag=`GallerySectionId.Forms`
                                Icon=`new SymbolIcon { Symbol = Symbol.Edit }`
                                AutomationProperties.AutomationId="GalleryNavForms" />
            <NavigationViewItem Content="Feedback" Tag=`GallerySectionId.Feedback`
                                Icon=`new SymbolIcon { Symbol = Symbol.Important }`
                                AutomationProperties.AutomationId="GalleryNavFeedback" />
            </.MenuItems>
            <Grid RowDefinitions=<>
                <RowDefinition Height=Auto />
                <RowDefinition />
                <RowDefinition Height=Auto />
            </>>
                <StackPanel Grid.Row=0 Spacing=`KitchenMetrics.InlineGap`
                            Margin=`new Thickness(KitchenMetrics.PageInset,KitchenMetrics.ControlGap,KitchenMetrics.PageInset,0)`>
                    <TextBlock Text="CodeKitchen Gallery — sample data is fake. No kitchen is open." FontWeight=`FontWeights.SemiBold` TextWrapping=Wrap />
                    <TextBlock Text=`$"Unknown gallery section '{launchOptions.UnknownSection}'. Showing Overview."`
                               Visibility=`Vis(launchOptions.UnknownSection is not null)`
                               Foreground=`theme.Critical.Value` TextWrapping=Wrap />
                    <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.CompactGap` VerticalAlignment=Center>
                        <TextBlock Text="Theme" VerticalAlignment=Center Foreground=`theme.SecondaryText.Value` />
                        <Button Content="System" AutomationProperties.AutomationId="GalleryThemeDefault"
                                @Click+=`SetThemeDefaultAsync()` />
                        <Button Content="Light" AutomationProperties.AutomationId="GalleryThemeLight"
                                @Click+=`SetThemeLightAsync()` />
                        <Button Content="Dark" AutomationProperties.AutomationId="GalleryThemeDark"
                                @Click+=`SetThemeDarkAsync()` />
                    </StackPanel>
                </StackPanel>
                <ScrollViewer Grid.Row=1 Padding=`KitchenMetrics.PageInsets`
                              VerticalScrollMode=Auto VerticalScrollBarVisibility=Auto
                              HorizontalScrollMode=Disabled HorizontalScrollBarVisibility=Disabled>
                    contentHost = <ContentControl HorizontalContentAlignment=Stretch />
                </ScrollViewer>
                <Border Grid.Row=2 BorderBrush=`theme.Divider.Value` BorderThickness=`new Thickness(0,1,0,0)`
                        Padding=`new Thickness(KitchenMetrics.PageInset,KitchenMetrics.CompactGap,KitchenMetrics.PageInset,KitchenMetrics.CompactGap)`>
                    <StackPanel Spacing=`KitchenMetrics.InlineGap`>
                        <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.ControlGap` VerticalAlignment=Center>
                            <TextBlock Text="Gallery event log" FontWeight=`FontWeights.SemiBold` VerticalAlignment=Center />
                            <Button Content="Clear" AutomationProperties.AutomationId="GalleryLogClear"
                                    @Click+=`ClearLogAsync()` />
                        </StackPanel>
                        <ScrollViewer MaxHeight=150 VerticalScrollMode=Auto VerticalScrollBarVisibility=Auto
                                      HorizontalScrollMode=Disabled HorizontalScrollBarVisibility=Disabled>
                            <StackPanel Spacing=`KitchenMetrics.InlineGap`>
                                if (`log.Entries.Count == 0`) {
                                    <TextBlock Text="No gallery events yet. Interact with a sample to log intent."
                                               Foreground=`theme.SecondaryText.Value` />
                                } else {
                                    foreach (entryIndex; var entry in `log.Entries`; `entryIndex`) {
                                        <TextBlock Text=`entry` FontSize=12 IsTextSelectionEnabled=true />
                                    }
                                }
                            </StackPanel>
                        </ScrollViewer>
                    </StackPanel>
                </Border>
            </Grid>
        </NavigationView>
    </root>
    """)]
public sealed partial class GalleryShell : IQuickMarkupComponent<UIElement>, IDisposable
{
    private GalleryLaunchOptions launchOptions = null!;
    private GalleryEventLog log = null!;
    private WindowDialogService dialogs = null!;
    private ToastsState toasts = null!;
    private KitchenTheme theme = KitchenTheme.Global;

    private IQuickMarkupComponent<UIElement>? _activeSection;
    private bool _updatingNavigationSelection;
    private bool _disposed;

    [QuickMarkupConstructor]
    private void Ctor(
        GalleryLaunchOptions launch,
        GalleryEventLog galleryLog,
        WindowDialogService windowDialogs,
        ToastsState galleryToasts)
    {
        launchOptions = launch;
        log = galleryLog;
        dialogs = windowDialogs;
        toasts = galleryToasts;
        Init(launch, galleryLog, windowDialogs, galleryToasts);
        NavigateTo(launch.Section);
    }

    private static Visibility Vis(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;

    private IQuickMarkupComponent<UIElement> CreateSection(GallerySectionId section) => section switch
    {
        GallerySectionId.Overview => new OverviewSection(log),
        GallerySectionId.Foundations => new FoundationsSection(log),
        GallerySectionId.Shared => new SharedComponentsSection(log),
        GallerySectionId.Controls => new ControlsSection(log),
        GallerySectionId.Orders => new OrdersSection(log),
        GallerySectionId.Benches => new BenchesSection(log),
        GallerySectionId.Chat => new ChatSection(log),
        GallerySectionId.Terminals => new TerminalsSection(log),
        GallerySectionId.Forms => new FormsSection(log, dialogs),
        GallerySectionId.Feedback => new FeedbackSection(log, toasts),
        _ => new OverviewSection(log)
    };

    private void NavigateTo(GallerySectionId section)
    {
        if (_disposed)
        {
            return;
        }

        DisposeActiveSection();
        _activeSection = CreateSection(section);
        contentHost.Content = _activeSection.MarkupNode;
        SelectNavigationItem(section);
    }

    private void SelectNavigationItem(GallerySectionId section)
    {
        var selectedItem = navView.MenuItems
            .OfType<NavigationViewItem>()
            .FirstOrDefault(item => item.Tag is GallerySectionId itemSection && itemSection == section);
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

    private Task OnNavigationSelectionChangedAsync()
    {
        if (_updatingNavigationSelection || navView.SelectedItem is not NavigationViewItem item)
        {
            return Task.CompletedTask;
        }

        if (item.Tag is GallerySectionId section)
        {
            NavigateTo(section);
        }

        return Task.CompletedTask;
    }

    private Task SetThemeDefaultAsync()
    {
        navView.RequestedTheme = ElementTheme.Default;
        log.Add("Gallery.Theme Default");
        return Task.CompletedTask;
    }

    private Task SetThemeLightAsync()
    {
        navView.RequestedTheme = ElementTheme.Light;
        log.Add("Gallery.Theme Light");
        return Task.CompletedTask;
    }

    private Task SetThemeDarkAsync()
    {
        navView.RequestedTheme = ElementTheme.Dark;
        log.Add("Gallery.Theme Dark");
        return Task.CompletedTask;
    }

    private Task ClearLogAsync()
    {
        log.Clear();
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        DisposeActiveSection();
        DisposeEffects();
    }

    private void DisposeActiveSection()
    {
        if (_activeSection is IDisposable disposable)
        {
            disposable.Dispose();
        }

        _activeSection?.DisposeEffects();
        _activeSection = null;
    }
}
