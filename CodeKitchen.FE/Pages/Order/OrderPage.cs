using CodeKitchen.FE;
using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Pages.Order;

[QuickMarkup("""
    using CodeKitchen.FE.Pages.Board;
    <root>
        <Grid>
            <StackPanel Spacing=`KitchenMetrics.SectionGap` MaxWidth=960>
                <Button Content="← Back to board" AutomationProperties.AutomationId="OrderBack"
                        HorizontalAlignment=Left @Click+=`await RequestNavigationAsync(KitchenPage.Board, null)` />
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
                        <TextBlock Text=`$"#{state.Detail?.Number:D3}"` FontSize=24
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
                <StackPanel Visibility=`Vis(state.Detail is not null)` Spacing=`KitchenMetrics.ControlGap`
                            Margin=`new Thickness(0,KitchenMetrics.SectionGap,0,0)`>
                    <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.ControlGap`>
                        <SectionHeading Title="Chat sessions" />
                        <ProgressRing IsActive=`chat.IsLoading` Visibility=`Vis(chat.IsLoading)`
                                      Width=`KitchenMetrics.ProgressIndicatorSize`
                                      Height=`KitchenMetrics.ProgressIndicatorSize` />
                    </StackPanel>
                    <InlineError Message=`chat.ErrorMessage ?? ""`
                                 Visibility=`Vis(chat.ErrorMessage is not null)` />
                    <Button Content="Retry chat load" AutomationProperties.AutomationId="ChatRetry"
                            HorizontalAlignment=Left
                            Visibility=`Vis(chat.ErrorMessage is not null && state.Detail is not null)`
                            @Click+=`await RetryChatAsync()` />
                    <TextBlock Visibility=`Vis(!chat.IsLoading && chat.ErrorMessage is null && chat.Sessions.Reactive.Count == 0)`
                               Text=`chat.CanCreateSessions ? "No chat sessions yet. Start one when you are ready to work with an agent." : "No chat sessions were created for this order."`
                               TextWrapping=Wrap />
                    <StackPanel Spacing=`KitchenMetrics.CompactGap`
                                Visibility=`Vis(chat.Sessions.Reactive.Count > 0)`>
                        foreach (var session in `chat.Sessions.Reactive`; `session.Id`) {
                            <Button Content=`SessionDisplayText(session)`
                                    HorizontalContentAlignment=Left
                                    AutomationProperties.AutomationId=`$"ChatSession_{session.Id}"`
                                    AutomationProperties.Name=`SessionDisplayText(session)`
                                    @Click+=`await OpenChatSessionAsync(session.Id)` />
                        }
                    </StackPanel>
                    <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.ControlGap`
                                Visibility=`Vis(chat.CanCreateSessions && chat.Profiles.Reactive.Count > 0)`>
                        <ComboBox Header="Agent profile" MinWidth=`KitchenMetrics.FormFieldWidth`
                                  ItemsSource=`chat.Profiles`
                                  SelectedItem=`chat.SelectedProfile`
                                  SelectedItem+=>`selected => chat.SelectedProfile = selected as AgentProfile`
                                  AutomationProperties.AutomationId="ChatAgentProfile"
                                  AutomationProperties.Name="Agent profile"
                                  ItemTemplate=template (AgentProfile? profile) {
                                      <TextBlock Text=`profile?.DisplayName` />
                                  } />
                        <Button Content="New chat" AutomationProperties.AutomationId="ChatNewSession"
                                IsEnabled=`!chat.IsPreparingSession`
                                VerticalAlignment=Bottom @Click+=`await CreateChatSessionAsync()` />
                        <ProgressRing IsActive=`chat.IsPreparingSession`
                                      Width=`KitchenMetrics.ProgressIndicatorSize`
                                      Height=`KitchenMetrics.ProgressIndicatorSize` />
                    </StackPanel>
                    <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.CompactGap`
                                Visibility=`Vis(chat.CanCreateSessions && chat.Profiles.Reactive.Count == 0 && !chat.IsLoading)`>
                        <TextBlock Text="Configure an agent profile in Settings to start a chat."
                                   VerticalAlignment=Center />
                        <Button Content="Open Settings" AutomationProperties.AutomationId="ChatOpenSettings"
                                @Click+=`await RequestNavigationAsync(KitchenPage.Settings, null)` />
                    </StackPanel>
                    <InlineError Message=`chat.ActionError ?? ""`
                                 Visibility=`Vis(chat.ActionError is not null)` />
                </StackPanel>
            </StackPanel>
        </Grid>
    </root>
    """)]
public sealed partial class OrderPage : IQuickMarkupComponent<UIElement>
{
    private OrderDetailsState state = null!;
    private OrderChatState chat = null!;
    private KitchenShellState Shell = null!;
    private WindowDialogService dialogs = null!;
    private ToastsState toasts = null!;
    private KitchenTheme theme = KitchenTheme.Global;

    private static Visibility Vis(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;

    public event Func<KitchenRouteRequest, Task>? NavigationRequested;

    [QuickMarkupConstructor]
    private void Ctor(
        OrderDetailsState orderState,
        OrderChatState orderChat,
        KitchenShellState shell,
        WindowDialogService windowDialogs,
        ToastsState toastState)
    {
        state = orderState;
        chat = orderChat;
        Shell = shell;
        dialogs = windowDialogs;
        toasts = toastState;
        Init(orderState, orderChat, Shell, windowDialogs, toastState);
    }

    public async Task ActivateAsync(CancellationToken ct)
    {
        if (Shell.SelectedOrderNumber is not { } number)
        {
            return;
        }

        await state.LoadAsync(number, ct);
        await chat.LoadOrderAsync(
            number,
            state.Detail?.Status == OrderStatus.Active,
            ct);
    }

    private static string SessionStatusText(ChatSessionStatus status) => status switch
    {
        ChatSessionStatus.Creating => "Starting",
        ChatSessionStatus.Idle => "Idle",
        ChatSessionStatus.Working => "Working",
        ChatSessionStatus.NeedsPermission => "Permission needed",
        ChatSessionStatus.NeedsQuestion => "Question needed",
        ChatSessionStatus.Failed => "Failed",
        ChatSessionStatus.Interrupted => "Interrupted",
        ChatSessionStatus.Unavailable => "Unavailable",
        ChatSessionStatus.Closed => "Closed",
        _ => "Unknown"
    };

    private static string SessionDisplayText(ChatSessionSummary session)
    {
        var restore = session.Capabilities.SessionHistoryReplay ? "" : " · Not history-restorable";
        return $"{session.Title} · {SessionStatusText(session.Status)} · {session.UpdatedAt.ToLocalTime():g}{restore}";
    }

    private Task OpenChatSessionAsync(string sessionId) =>
        RequestNavigationAsync(KitchenPage.ChatSession, Shell.SelectedOrderNumber, sessionId);

    private async Task CreateChatSessionAsync()
    {
        var preparation = await chat.PrepareNewSessionAsync(CancellationToken.None);
        if (!preparation.IsSuccess || preparation.Value is not { } prepared)
        {
            return;
        }

        var accepted = prepared.RestoreWarning is null;
        if (prepared.RestoreWarning is { } warning)
        {
            var dialog = new ContentDialog
            {
                Title = "Chat history cannot be restored",
                Content = new TextBlock { Text = warning, TextWrapping = TextWrapping.Wrap },
                PrimaryButtonText = "Continue",
                SecondaryButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Secondary
            };
            AutomationProperties.SetAutomationId(dialog, "ChatRestoreWarning");
            try
            {
                accepted = await dialogs.ShowAsync(dialog) == ContentDialogResult.Primary;
            }
            catch
            {
                await chat.CancelPreparationAsync(CancellationToken.None);
                throw;
            }
        }

        if (!accepted)
        {
            await chat.CancelPreparationAsync(CancellationToken.None);
            return;
        }

        if (await chat.CreatePreparedSessionAsync(accepted, CancellationToken.None))
        {
            toasts.Add("Chat session created.");
            if (chat.SelectedSession is { } session)
            {
                await OpenChatSessionAsync(session.Id);
            }
        }
    }

    private Task RetryChatAsync() =>
        state.Detail is { } order
            ? chat.LoadOrderAsync(order.Number, order.Status == OrderStatus.Active, CancellationToken.None)
            : Task.CompletedTask;

    private async Task ServeAsync()
    {
        var number = state.Detail?.Number;
        if (await state.ServeAsync())
        {
            if (number is { } servedNumber)
            {
                toasts.Add($"Order #{servedNumber:D3} served.");
            }

            await RequestNavigationAsync(KitchenPage.Board, null);
        }
    }

    private async Task AbandonAsync()
    {
        var number = state.Detail?.Number;
        if (await state.AbandonAsync())
        {
            if (number is { } abandonedNumber)
            {
                toasts.Add($"Order #{abandonedNumber:D3} abandoned.");
            }

            await RequestNavigationAsync(KitchenPage.Board, null);
        }
    }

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
            SecondaryButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Secondary
        };
        if (await dialogs.ShowAsync(dialog) == ContentDialogResult.Primary)
        {
            if (await state.AbandonAndDiscardAsync())
            {
                toasts.Add($"Order #{order.Number:D3} abandoned.");
                await RequestNavigationAsync(KitchenPage.Board, null);
            }
        }
    }

    private Task RequestNavigationAsync(KitchenPage page, long? orderNumber) =>
        RequestNavigationAsync(page, orderNumber, null);

    private Task RequestNavigationAsync(KitchenPage page, long? orderNumber, string? sessionId) =>
        NavigationRequested is { } navigate
            ? navigate(new KitchenRouteRequest(page, orderNumber, sessionId))
            : Task.CompletedTask;
}
