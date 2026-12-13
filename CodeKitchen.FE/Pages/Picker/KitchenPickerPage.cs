using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Pages;

[QuickMarkup("""
    <root>
        <ScrollViewer>
            <StackPanel Spacing=24 MaxWidth=720 Margin=`new Thickness(24,48,24,24)`
                        HorizontalAlignment=Center @Loaded+=`await LoadOnceAsync()`>
                <StackPanel Spacing=8>
                    <TextBlock Text="Welcome to CodeKitchen" FontSize=32 FontWeight=`FontWeights.SemiBold` />
                    <TextBlock Text="Open a local Git repository to manage its orders and benches."
                               FontSize=16 Opacity=0.75 TextWrapping=Wrap />
                </StackPanel>
                <Button HorizontalAlignment=Stretch HorizontalContentAlignment=Stretch
                        Padding=`new Thickness(16,14,16,14)` IsEnabled=`!IsOpening`
                        AutomationProperties.AutomationId="PickerChooseFolder"
                        @Click+=`await ChooseFolderAsync()`>
                    <Grid ColumnSpacing=12 ColumnDefinitions=<>
                        <ColumnDefinition Width=Auto />
                        <ColumnDefinition />
                    </>>
                        <SymbolIcon Symbol=Folder VerticalAlignment=Center />
                        <StackPanel Grid.Column=1 Spacing=2 VerticalAlignment=Center>
                            <TextBlock Text="Choose repository folder" FontSize=16
                                       FontWeight=`FontWeights.SemiBold` />
                            <TextBlock Text="Browse to a repository on this computer" Opacity=0.75 />
                        </StackPanel>
                    </Grid>
                </Button>
                <StackPanel Orientation=Horizontal Spacing=8>
                    <ProgressRing IsActive=`IsOpening` Width=20 Height=20 />
                    <TextBlock Visibility=`Vis(IsOpening)` Text="Opening repository…" VerticalAlignment=Center />
                </StackPanel>
                <TextBlock Visibility=`Vis(OpenError is not null)` Text=`OpenError` Foreground=`errorBrush`
                           TextWrapping=Wrap />
                <StackPanel Spacing=8>
                    <TextBlock Text="Recent repositories" FontSize=18 FontWeight=`FontWeights.SemiBold` />
                    <ProgressRing Visibility=`Vis(IsLoading)` IsActive=true Width=24 Height=24 />
                    <TextBlock Visibility=`Vis(ErrorMessage is not null)` Text=`ErrorMessage` Foreground=`errorBrush`
                               TextWrapping=Wrap />
                    if (`Recents.Count == 0 && !IsLoading && ErrorMessage is null`)
                    {
                        <TextBlock Text="Repositories you open will appear here." Opacity=0.7 />
                    }
                    <StackPanel Spacing=6>
                        foreach (var recent in `Recents`) {
                            <Button HorizontalAlignment=Stretch HorizontalContentAlignment=Stretch
                                    IsEnabled=`!IsOpening`
                                    AutomationProperties.AutomationId=`$"PickerRecent_{recent.Id}"`
                                    @Click+=`await OpenRecentAsync(recent)`>
                                <Grid ColumnSpacing=12 ColumnDefinitions=<>
                                    <ColumnDefinition Width=Auto />
                                    <ColumnDefinition />
                                </>>
                                    <SymbolIcon Symbol=Folder VerticalAlignment=Center />
                                    <StackPanel Grid.Column=1 Spacing=2 VerticalAlignment=Center>
                                        <TextBlock Text=`recent.Name` FontWeight=`FontWeights.SemiBold` />
                                        <TextBlock Text=`recent.RepositoryRoot` Opacity=0.75
                                                   TextTrimming=CharacterEllipsis />
                                    </StackPanel>
                                </Grid>
                            </Button>
                        }
                    </StackPanel>
                </StackPanel>
            </StackPanel>
        </ScrollViewer>
    </root>
    """)]
public sealed partial class KitchenPickerPage : IQuickMarkupComponent<UIElement>
{
    private KitchenPickerState state = null!;
    private WindowFolderPickerService folderPicker = null!;
    private bool _hasLoaded;

    private Brush errorBrush => (Brush)global::Microsoft.UI.Xaml.Application.Current.Resources["SystemFillColorCriticalBrush"];

    private bool IsOpening => state.IsOpening;

    private bool IsLoading => state.IsLoading;

    private string? OpenError => state.OpenError;

    private string? ErrorMessage => state.ErrorMessage;

    private IReadOnlyList<RecentKitchen> Recents => state.Recents;

    private static Visibility Vis(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;

    [QuickMarkupConstructor]
    private void Ctor(KitchenPickerState pickerState, WindowFolderPickerService picker)
    {
        state = pickerState;
        folderPicker = picker;
        Init(pickerState, picker);
    }

    private async Task LoadOnceAsync()
    {
        if (_hasLoaded)
        {
            return;
        }

        _hasLoaded = true;
        await state.LoadRecentAsync(CancellationToken.None);
    }

    private async Task ChooseFolderAsync()
    {
        try
        {
            var folder = await folderPicker.PickRepositoryFolderAsync();
            if (folder is not null)
            {
                await state.OpenFolderAsync(folder);
            }
        }
        catch (Exception ex)
        {
            state.OpenError = ex.Message;
        }
    }

    private async Task OpenRecentAsync(RecentKitchen recent)
    {
        await state.OpenFolderAsync(recent.RepositoryRoot);
    }
}
