using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Pages.Order;

[QuickMarkup("""
    <root>
        <Grid>
            <StackPanel Spacing=`KitchenMetrics.SectionGap` MaxWidth=`KitchenMetrics.ContentMaxWidth`>
                <LoadingState Label="Loading order…" IsActive=`state.IsLoading`
                              Visibility=`Vis(state.IsLoading)` />
                <InlineError Message=`state.ErrorMessage ?? ""`
                             Visibility=`Vis(state.ErrorMessage is not null)` />
                <Button Content="Retry" AutomationProperties.AutomationId="OrderRetry"
                        HorizontalAlignment=Left
                        Visibility=`Vis(state.ErrorMessage is not null && Shell.SelectedOrderNumber is not null)`
                        @Click+=`await ActivateAsync(CancellationToken.None)` />
                <StackPanel Visibility=`Vis(state.Detail is not null)` Spacing=`KitchenMetrics.CompactGap`>
                    <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.ControlGap`>
                        <TextBlock Text=`$"#{state.Detail?.Number:D3}"` FontSize=`KitchenMetrics.PageTitleSize`
                                   FontWeight=`FontWeights.SemiBold` />
                        <OrderStatusLabel Status=`state.Detail?.Status ?? OrderStatus.Planned` />
                        <TextBlock Visibility=`Vis(state.Detail?.Bench is not null)`
                                   Text=`$"Bench {state.Detail?.Bench?.Number:D2}"` VerticalAlignment=Center
                                   Foreground=`theme.SecondaryText.Value` />
                    </StackPanel>
                    <TextBlock Text=`state.Detail?.Title ?? ""` FontSize=20
                               FontWeight=`FontWeights.SemiBold` TextWrapping=Wrap />
                    <TextBlock Visibility=`Vis(state.Detail?.BranchName is not null)`
                               Text=`$"Branch: {state.Detail?.BranchName}"`
                               Foreground=`theme.SecondaryText.Value` />
                    <TextBlock Visibility=`Vis(state.Detail?.BaseRef is not null)`
                               Text=`$"Base: {state.Detail?.BaseRef}"`
                               Foreground=`theme.SecondaryText.Value` />
                    <InlineError Message=`state.Detail?.Diagnostic ?? ""`
                                 Visibility=`Vis(state.Detail?.Diagnostic is not null)` />
                    <InlineError Message=`state.ActionError ?? ""`
                                 Visibility=`Vis(state.ActionError is not null)` />
                    <StackPanel Visibility=`Vis(state.Detail?.Status == OrderStatus.Active)`
                                Orientation=Horizontal Spacing=`KitchenMetrics.CompactGap`
                                Margin=`new Thickness(0,KitchenMetrics.CardInset,0,0)`>
                        <Button Content="Mark as served" AutomationProperties.AutomationId="OrderServe"
                                IsEnabled=`state.Detail?.Bench?.Health == BenchHealth.Ok`
                                @Click+=`await ServeAsync()` />
                        <Button Content="Abandon" AutomationProperties.AutomationId="OrderAbandon"
                                @Click+=`await AbandonAsync()` />
                        <Button Content="Discard and abandon…" AutomationProperties.AutomationId="OrderDiscardRequest"
                                @Click+=`await RequestAbandonAndDiscardAsync()` />
                        <ProgressRing Visibility=`Vis(state.IsServing || state.IsAbandoning)` IsActive=true
                                      Width=`KitchenMetrics.ProgressIndicatorSize`
                                      Height=`KitchenMetrics.ProgressIndicatorSize` />
                    </StackPanel>
                </StackPanel>
            </StackPanel>
        </Grid>
    </root>
    """)]
public sealed partial class OrderPage : IQuickMarkupComponent<UIElement>
{
    private OrderDetailsState state = null!;
    private KitchenShellState Shell = null!;
    private WindowDialogService dialogs = null!;
    private ToastsState toasts = null!;
    private KitchenTheme theme = KitchenTheme.Global;

    private static Visibility Vis(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;

    public event Func<KitchenRouteRequest, Task>? NavigationRequested;

    [QuickMarkupConstructor]
    private void Ctor(
        OrderDetailsState orderState,
        KitchenShellState shell,
        WindowDialogService windowDialogs,
        ToastsState toastState)
    {
        state = orderState;
        Shell = shell;
        dialogs = windowDialogs;
        toasts = toastState;
        Init(orderState, shell, windowDialogs, toastState);
    }

    public Task ActivateAsync(CancellationToken ct) =>
        Shell.SelectedOrderNumber is { } number ? state.LoadAsync(number, ct) : Task.CompletedTask;

    private async Task ServeAsync()
    {
        if (state.Detail is not { } order || !await ConfirmTerminalShutdownAsync(order, "Serve"))
        {
            return;
        }

        if (await state.ServeAsync())
        {
            toasts.Add($"Order #{order.Number:D3} served.");
            await NavigateToBoardAsync();
        }
    }

    private async Task AbandonAsync()
    {
        if (state.Detail is not { } order || !await ConfirmTerminalShutdownAsync(order, "Abandon"))
        {
            return;
        }

        if (await state.AbandonAsync())
        {
            toasts.Add($"Order #{order.Number:D3} abandoned.");
            await NavigateToBoardAsync();
        }
    }

    private async Task RequestAbandonAndDiscardAsync()
    {
        if (state.Detail is not { } order)
        {
            return;
        }

        var message = order.Bench is null
            ? "This resets the bench working tree and abandons the order. Ignored files are preserved."
            : "This resets the bench working tree and abandons the order. Ignored files are preserved. "
                + "Integrated terminal processes for this order will be stopped.";
        var dialog = new ContentDialog
        {
            Title = $"Discard changes and abandon order #{order.Number:D3}?",
            Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
            PrimaryButtonText = "Discard and abandon",
            SecondaryButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Secondary
        };
        AutomationProperties.SetAutomationId(dialog, "OrderDiscardConfirmation");
        if (await dialogs.ShowAsync(dialog) == ContentDialogResult.Primary
            && await state.AbandonAndDiscardAsync())
        {
            toasts.Add($"Order #{order.Number:D3} abandoned.");
            await NavigateToBoardAsync();
        }
    }

    private async Task<bool> ConfirmTerminalShutdownAsync(OrderDetail order, string action)
    {
        if (order.Bench is null)
        {
            return true;
        }

        var dialog = new ContentDialog
        {
            Title = $"{action} order #{order.Number:D3}?",
            Content = new TextBlock
            {
                Text = $"Integrated terminal processes for this order will be stopped before bench {order.Bench.Number:D2} is released.",
                TextWrapping = TextWrapping.Wrap
            },
            PrimaryButtonText = action,
            SecondaryButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Secondary
        };
        AutomationProperties.SetAutomationId(dialog, $"Order{action}Confirmation");
        return await dialogs.ShowAsync(dialog) == ContentDialogResult.Primary;
    }

    private Task NavigateToBoardAsync() =>
        NavigationRequested is { } navigate
            ? navigate(new KitchenRouteRequest(KitchenPage.Board, null))
            : Task.CompletedTask;
}
