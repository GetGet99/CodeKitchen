using CodeKitchen.FE;
using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Pages.Benches;

[QuickMarkup("""
    <root>
        <StackPanel Spacing=12 @Loaded+=`await LoadOnceAsync()`>
            <TextBlock Text="Kitchen Benches" FontSize=28 FontWeight=`FontWeights.SemiBold` />
            <TextBlock Visibility=`Vis(ErrorMessage is not null)` Text=`ErrorMessage` Foreground=`errorBrush` />
            <ProgressRing Visibility=`Vis(IsLoading && Benches.Count == 0)` IsActive=true />
            <TextBlock Visibility=`Vis(Capacity is not null)` Text=`$"Owned: {Capacity?.OwnedBenches} · Available: {Capacity?.AvailableBenches} · Warning: {Capacity?.WarningLimit} · Max: {Capacity?.MaxLimit}"` Opacity=0.7 />
            <TextBlock Visibility=`Vis(RemovalReport is not null)` Text=`RemovalReport` Foreground=`successBrush` />
            <TextBlock Visibility=`Vis(ActionError is not null)` Text=`ActionError` Foreground=`errorBrush` />

            <StackPanel Spacing=6>
                foreach (var bench in `Benches`) {
                    <Border CornerRadius=8 Background=`cardBackground` BorderBrush=`cardStroke` BorderThickness=1 Padding=12>
                        <Grid>
                            <StackPanel Spacing=4>
                                <StackPanel Orientation=Horizontal Spacing=8>
                                    <TextBlock Text=`$"Bench {bench.Number:D2}"` FontWeight=`FontWeights.SemiBold` />
                                    <TextBlock Text=`bench.State.ToString()` Opacity=0.7 />
                                    <TextBlock Text=`bench.Health.ToString()` Opacity=0.7 Foreground=`HealthBrush(bench.Health)` />
                                </StackPanel>
                                <Button Visibility=`Vis(bench.OrderNumber is not null)` Content=`$"Order #{bench.OrderNumber.GetValueOrDefault():D3}"` Padding=0 HorizontalAlignment=Left
                                        AutomationProperties.AutomationId=`$"BenchOrderLink_{bench.Number}"`
                                        @Click+=`OpenOrder(bench.OrderNumber.GetValueOrDefault())` />
                                <TextBlock Visibility=`Vis(bench.Diagnostic is not null)` Text=`bench.Diagnostic` Opacity=0.7 TextWrapping=Wrap />
                            </StackPanel>
                            <StackPanel Orientation=Horizontal Spacing=8 HorizontalAlignment=Right VerticalAlignment=Top>
                                <Button Visibility=`Vis(bench.State == BenchState.Available)` Content="Delete" AutomationProperties.AutomationId=`$"BenchDelete_{bench.Number}"`
                                        @Click+=`await RequestRemovalAsync(bench.Number)` />
                                <Button Visibility=`Vis(bench.State == BenchState.Available)` Content="Release ownership" AutomationProperties.AutomationId=`$"BenchRelease_{bench.Number}"`
                                        @Click+=`await RequestReleaseAsync(bench.Number)` />
                                <Button Content="Recheck" AutomationProperties.AutomationId=`$"BenchRecheck_{bench.Number}"`
                                        @Click+=`await RecheckAsync(bench.Number)` />
                                <Button Visibility=`Vis(bench.State != BenchState.Available && bench.OrderNumber is not null)` Content="Open order" AutomationProperties.AutomationId=`$"BenchOpenOrder_{bench.Number}"`
                                         @Click+=`OpenOrder(bench.OrderNumber.GetValueOrDefault())` />
                            </StackPanel>
                        </Grid>
                    </Border>
                }
            </StackPanel>

            <Button Content="Remove all unused benches" AutomationProperties.AutomationId="RemoveUnused"
                    HorizontalAlignment=Left Margin=`new Thickness(0,8,0,0)`
                    IsEnabled=`!IsRemovingAll`
                    @Click+=`await RemoveUnusedAsync()` />

        </StackPanel>
    </root>
    """)]
public sealed partial class BenchesPage : IQuickMarkupComponent<UIElement>
{
    private BenchesState state = null!;
    private WindowDialogService dialogs = null!;
    private bool _hasLoaded;

    private Brush errorBrush => (Brush)global::Microsoft.UI.Xaml.Application.Current.Resources["SystemFillColorCriticalBrush"];
    private Brush successBrush => (Brush)global::Microsoft.UI.Xaml.Application.Current.Resources["SystemFillColorSuccessBrush"];
    private Brush cardBackground => (Brush)global::Microsoft.UI.Xaml.Application.Current.Resources["CardBackgroundFillColorDefaultBrush"];
    private Brush cardStroke => (Brush)global::Microsoft.UI.Xaml.Application.Current.Resources["CardStrokeColorDefaultBrush"];

    private bool IsLoading => state.IsLoading;
    private string? ErrorMessage => state.ErrorMessage;
    private bool IsRemovingAll => state.IsRemovingAll;
    private string? RemovalReport => state.RemovalReport;
    private string? ActionError => state.ActionError;
    private IReadOnlyList<BenchInfo> Benches => state.Benches;
    private KitchenCapacity? Capacity => state.Capacity;

    private static Visibility Vis(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;

    private Brush HealthBrush(BenchHealth health) => health switch
    {
        BenchHealth.Ok => (Brush)global::Microsoft.UI.Xaml.Application.Current.Resources["SystemFillColorSuccessBrush"],
        BenchHealth.Dirty => (Brush)global::Microsoft.UI.Xaml.Application.Current.Resources["SystemFillColorCautionBrush"],
        _ => errorBrush
    };

    [QuickMarkupConstructor]
    private void Ctor(BenchesState benchesState, WindowDialogService windowDialogs)
    {
        state = benchesState;
        dialogs = windowDialogs;
        Init(benchesState, windowDialogs);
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

    private void OpenOrder(long number) => state.OpenOrder(number);

    private async Task RecheckAsync(long number)
    {
        await state.RecheckAsync(number);
    }

    private async Task RequestRemovalAsync(long number)
    {
        var dialog = new ContentDialog
        {
            Title = "Delete bench",
            Content = new TextBlock
            {
                Text = $"Remove bench {number:D2} and its worktree?",
                TextWrapping = TextWrapping.Wrap
            },
            PrimaryButtonText = "Delete",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close
        };
        if (await dialogs.ShowAsync(dialog) == ContentDialogResult.Primary)
        {
            await state.RemoveAsync(number);
        }
    }

    private async Task RequestReleaseAsync(long number)
    {
        var dialog = new ContentDialog
        {
            Title = "Release ownership",
            Content = new TextBlock
            {
                Text = $"Stop managing bench {number:D2}? The directory stays on disk.",
                TextWrapping = TextWrapping.Wrap
            },
            PrimaryButtonText = "Release ownership",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close
        };
        if (await dialogs.ShowAsync(dialog) == ContentDialogResult.Primary)
        {
            await state.ReleaseOwnershipAsync(number);
        }
    }

    private async Task RemoveUnusedAsync()
    {
        await state.RemoveUnusedAsync();
    }
}
