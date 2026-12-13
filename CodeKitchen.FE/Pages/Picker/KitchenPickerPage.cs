using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Pages;

[QuickMarkup("""
    <root>
        <StackPanel Spacing=16 MaxWidth=640 @Loaded+=`await LoadOnceAsync()`>
            <TextBlock Text="Open a git repository" FontSize=28 FontWeight=`FontWeights.SemiBold` />
            <TextBox Header="Repository folder" PlaceholderText="/path/to/repository"
                     AutomationProperties.AutomationId="PickerFolderPath"
                     Text<=>`FolderPath` />
            <StackPanel Orientation=Horizontal Spacing=8>
                <Button Content="Open Kitchen" AutomationProperties.AutomationId="PickerOpen"
                        IsEnabled=`!IsOpening`
                        @Click+=`await OpenAsync()` />
                <ProgressRing IsActive=`IsOpening` Width=20 Height=20 />
            </StackPanel>
            <TextBlock Visibility=`Vis(OpenError is not null)` Text=`OpenError` Foreground=`errorBrush` />
            <TextBlock Text="Recent kitchens" FontWeight=`FontWeights.SemiBold` Margin=`new Thickness(0,24,0,0)` />
            <ProgressRing Visibility=`Vis(IsLoading)` IsActive=true />
            <TextBlock Visibility=`Vis(ErrorMessage is not null)` Text=`ErrorMessage` Foreground=`errorBrush` />
            <StackPanel Spacing=4>
                foreach (var recent in `Recents`) {
                    <Button Content=`recent.RepositoryRoot` HorizontalAlignment=Stretch
                            AutomationProperties.AutomationId=`$"PickerRecent_{recent.RepositoryRoot}"`
                            @Click+=`await OpenRecentAsync(recent)` />
                }
            </StackPanel>
        </StackPanel>
    </root>
    """)]
public sealed partial class KitchenPickerPage : IQuickMarkupComponent<UIElement>
{
    private KitchenPickerState state = null!;
    private bool _hasLoaded;

    private Brush errorBrush => (Brush)global::Microsoft.UI.Xaml.Application.Current.Resources["SystemFillColorCriticalBrush"];

    private string FolderPath
    {
        get => state.FolderPath;
        set => state.FolderPath = value;
    }

    private bool IsOpening => state.IsOpening;

    private bool IsLoading => state.IsLoading;

    private string? OpenError => state.OpenError;

    private string? ErrorMessage => state.ErrorMessage;

    private IReadOnlyList<RecentKitchen> Recents => state.Recents;

    private static Visibility Vis(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;

    [QuickMarkupConstructor]
    private void Ctor(KitchenPickerState pickerState)
    {
        state = pickerState;
        Init(pickerState);
    }

    private async Task LoadAsync()
    {
        await state.LoadRecentAsync(CancellationToken.None);
    }

    private async Task LoadOnceAsync()
    {
        if (_hasLoaded)
        {
            return;
        }

        _hasLoaded = true;
        await LoadAsync();
    }

    private async Task OpenAsync()
    {
        await state.OpenFolderAsync();
    }

    private async Task OpenRecentAsync(RecentKitchen recent)
    {
        state.FolderPath = recent.RepositoryRoot;
        await OpenAsync();
    }
}
