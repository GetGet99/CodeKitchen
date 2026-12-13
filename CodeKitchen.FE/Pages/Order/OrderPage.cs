using CodeKitchen.FE;
using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Pages.Order;

[QuickMarkup("""
    using CodeKitchen.FE.Pages.Board;
    <root>
        <Grid @Loaded+=`await LoadOnceAsync()`>
            <StackPanel Spacing=16 MaxWidth=760>
                <Button Content="← Back to board" AutomationProperties.AutomationId="OrderBack"
                        HorizontalAlignment=Left @Click+=`Shell.BackToBoard()` />
                <ProgressRing Visibility=`Vis(state.IsLoading)` IsActive=true />
                <TextBlock Visibility=`Vis(state.ErrorMessage is not null)` Text=`state.ErrorMessage` Foreground=`errorBrush` />
                <StackPanel Visibility=`Vis(state.Detail is not null)` Spacing=8>
                    <StackPanel Orientation=Horizontal Spacing=8>
                        <TextBlock Text=`$"#{state.Detail?.Number:D3}"` FontSize=24 FontWeight=`FontWeights.SemiBold` />
                        <OrderStatusIcon(`state.Detail?.Status ?? OrderStatus.Planned`) />
                        <TextBlock Text=`state.Detail?.Status.ToString() ?? ""` VerticalAlignment=Center Opacity=0.7 />
                        <TextBlock Visibility=`Vis(state.Detail?.Bench is not null)` Text=`$"Bench {state.Detail?.Bench?.Number:D2}"` VerticalAlignment=Center Opacity=0.7 />
                    </StackPanel>
                    <TextBlock Text=`state.Detail?.Title ?? ""` FontSize=20 FontWeight=`FontWeights.SemiBold` TextWrapping=Wrap />
                    <TextBlock Visibility=`Vis(state.Detail?.BranchName is not null)` Text=`$"Branch: {state.Detail?.BranchName}"` Opacity=0.7 />
                    <TextBlock Visibility=`Vis(state.Detail?.BaseRef is not null)` Text=`$"Base: {state.Detail?.BaseRef}"` Opacity=0.7 />
                    <TextBlock Visibility=`Vis(state.ActionError is not null)` Text=`state.ActionError` Foreground=`errorBrush` />
                    <StackPanel Visibility=`Vis(state.Detail?.Status == OrderStatus.Active)` Orientation=Horizontal Spacing=8 Margin=`new Thickness(0,16,0,0)`>
                        <Button Content="Mark as served" AutomationProperties.AutomationId="OrderServe"
                                IsEnabled=`state.Detail?.Bench?.Health == BenchHealth.Ok`
                                @Click+=`await ServeAsync()` />
                        <Button Content="Abandon" AutomationProperties.AutomationId="OrderAbandon"
                                @Click+=`await AbandonAsync()` />
                        <Button Content="Discard and abandon…" AutomationProperties.AutomationId="OrderDiscardRequest"
                                @Click+=`await RequestAbandonAndDiscardAsync()` />
                        <ProgressRing Visibility=`Vis(state.IsServing || state.IsAbandoning)` IsActive=true Width=20 Height=20 />
                    </StackPanel>
                </StackPanel>
            </StackPanel>
        </Grid>
    </root>
    """)]
public sealed partial class OrderPage : IQuickMarkupComponent<UIElement>
{
    private OrderDetailsState state = null!;
    private KitchenShellState Shell = new();
    private WindowDialogService dialogs = null!;
    private bool _hasLoaded;

    private Brush errorBrush => (Brush)global::Microsoft.UI.Xaml.Application.Current.Resources["SystemFillColorCriticalBrush"];

    private static Visibility Vis(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;

    [QuickMarkupConstructor]
    private void Ctor(OrderDetailsState orderState, KitchenShellState shell, WindowDialogService windowDialogs)
    {
        state = orderState;
        Shell = shell;
        dialogs = windowDialogs;
        Init(orderState, Shell, windowDialogs);
    }

    private async Task LoadAsync()
    {
        if (Shell.SelectedOrderNumber is { } number)
        {
            await state.LoadAsync(number, CancellationToken.None);
        }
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

    private Task ServeAsync() => state.ServeAsync();

    private Task AbandonAsync() => state.AbandonAsync();

    private async Task RequestAbandonAndDiscardAsync()
    {
        if (state.Detail is not { } order)
        {
            return;
        }

        var dialog = new ContentDialog
        {
            Title = $"Discard changes and abandon order #{order.Number:D3}?",
            Content = new TextBlock
            {
                Text = "This resets the bench working tree and abandons the order. Ignored files are preserved.",
                TextWrapping = TextWrapping.Wrap
            },
            PrimaryButtonText = "Discard and abandon",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close
        };
        if (await dialogs.ShowAsync(dialog) == ContentDialogResult.Primary)
        {
            await state.AbandonAndDiscardAsync();
        }
    }
}
