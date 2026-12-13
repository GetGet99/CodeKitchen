using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Pages.Logbook;

[QuickMarkup("""
    <root>
        <StackPanel Spacing=12 @Loaded+=`await LoadOnceAsync()`>
            <TextBlock Text="Logbook" FontSize=28 FontWeight=`FontWeights.SemiBold` />
            <TextBlock Text="Finished orders" Opacity=0.7 />
            <TextBlock Visibility=`Vis(ErrorMessage is not null)` Text=`ErrorMessage` Foreground=`errorBrush` />
            <ProgressRing Visibility=`Vis(IsLoading && Finished.Count == 0)` IsActive=true />
            <EmptyState(`"No finished orders yet"`) Visibility=`Vis(Finished.Count == 0 && !IsLoading)` />
            <StackPanel Spacing=6>
                foreach (var card in `Finished`) {
                    <Border CornerRadius=8 Background=`cardBackground` BorderBrush=`cardStroke` BorderThickness=1 Padding=12>
                        <Grid>
                            <StackPanel Orientation=Horizontal Spacing=12>
                                <TextBlock Text=`$"#{card.Number:D3}"` FontWeight=`FontWeights.SemiBold` VerticalAlignment=Center />
                                <StackPanel Spacing=2>
                                    <TextBlock Text=`card.Title` FontWeight=`FontWeights.SemiBold` TextWrapping=Wrap />
                                    <StackPanel Orientation=Horizontal Spacing=8>
                                        <TextBlock Text=`card.Status.ToString()` Opacity=0.7 />
                                        <TextBlock Visibility=`Vis(card.FinishedAt is not null)` Text=`$"Finished {card.FinishedAt:g}"` Opacity=0.7 />
                                    </StackPanel>
                                </StackPanel>
                            </StackPanel>
                            <Button Content="Open" AutomationProperties.AutomationId=`$"LogbookOpen_{card.Number}"`
                                    HorizontalAlignment=Right VerticalAlignment=Center
                                    @Click+=`OpenOrder(card.Number)` />
                        </Grid>
                    </Border>
                }
            </StackPanel>
        </StackPanel>
    </root>
    """)]
public sealed partial class LogbookPage : IQuickMarkupComponent<UIElement>
{
    private LogbookState state = null!;
    private KitchenShellState Shell = new();
    private bool _hasLoaded;

    private Brush errorBrush => (Brush)global::Microsoft.UI.Xaml.Application.Current.Resources["SystemFillColorCriticalBrush"];
    private Brush cardBackground => (Brush)global::Microsoft.UI.Xaml.Application.Current.Resources["CardBackgroundFillColorDefaultBrush"];
    private Brush cardStroke => (Brush)global::Microsoft.UI.Xaml.Application.Current.Resources["CardStrokeColorDefaultBrush"];

    private bool IsLoading => state.IsLoading;
    private string? ErrorMessage => state.ErrorMessage;
    private IReadOnlyList<OrderCard> Finished => state.Finished;

    private static Visibility Vis(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;

    [QuickMarkupConstructor]
    private void Ctor(LogbookState logbookState, KitchenShellState shell)
    {
        state = logbookState;
        Shell = shell;
        Init(logbookState, Shell);
    }

    private async Task LoadAsync()
    {
        await state.LoadAsync(CancellationToken.None);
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

    private void OpenOrder(long number) => Shell.OpenOrder(number);
}
