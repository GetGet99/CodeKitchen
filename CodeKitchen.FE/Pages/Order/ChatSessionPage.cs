using CodeKitchen.FE.Features.Chat.Components;
using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Pages.Order;

[QuickMarkup("""
    <root>
        <Grid RowDefinitions=<>
            <RowDefinition Height=Auto />
            <RowDefinition Height=Auto />
            <RowDefinition />
            <RowDefinition Height=Auto />
        </>>
            <StackPanel Grid.Row=0 Spacing=`KitchenMetrics.CompactGap`
                        Margin=`new Thickness(0,0,0,KitchenMetrics.ControlGap)`>
                <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.ControlGap`>
                    <Button Content="← Back to order" AutomationProperties.AutomationId="ChatBackToOrder"
                            @Click+=`await BackToOrderAsync()` />
                    <TextBlock Text=`$"#{Shell.SelectedOrderNumber.GetValueOrDefault():D3}"`
                               VerticalAlignment=Center
                               Foreground=`theme.SecondaryText.Value` />
                    <TextBlock Text=`state.Detail?.Title ?? ""` VerticalAlignment=Center
                               TextTrimming=CharacterEllipsis />
                    <ProgressRing IsActive=`chat.IsOpeningSession`
                                  Width=`KitchenMetrics.ProgressIndicatorSize`
                                  Height=`KitchenMetrics.ProgressIndicatorSize` />
                </StackPanel>
                <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.ControlGap`>
                    <TextBlock Text=`chat.SelectedSession?.Title ?? "Chat session"`
                               FontSize=`KitchenMetrics.SectionTitleSize`
                               FontWeight=`FontWeights.SemiBold` />
                    <TextBlock Text=`chat.SelectedSession is { } session ? SessionStatusText(session.Status) : ""`
                               VerticalAlignment=Center
                               Foreground=`theme.SecondaryText.Value` />
                    <Button Content="Stop turn" AutomationProperties.AutomationId="ChatCancelTurn"
                            Visibility=`Vis(chat.CanCancelTurn)`
                            @Click+=`await CancelChatTurnAsync()` />
                </StackPanel>
                <TextBlock Text=`chat.SelectedSession is { } selected ? SessionRestoreText(selected.Capabilities) : ""`
                           TextWrapping=Wrap
                           Visibility=`Vis(chat.SelectedSession is { } selected && !selected.Capabilities.SessionHistoryReplay)` />
            </StackPanel>
            <WrapPanel Grid.Row=1 Margin=`new Thickness(0,0,0,KitchenMetrics.CompactGap)`
                       Visibility=`Vis(chat.CanCreateSessions
                           && chat.SelectedSession?.Capabilities.AgentConfigurationOptions == true
                           && chat.ConfigurationOptions.Reactive.Count > 0)`>
                foreach (var optionIndex in `Enumerable.Range(0, chat.ConfigurationOptions.Reactive.Count)`; `optionIndex`) {
                    <Border Margin=`new Thickness(0,0,KitchenMetrics.ControlGap,KitchenMetrics.CompactGap)`>
                        <ChatConfigurationPicker Option=`chat.ConfigurationOptions[optionIndex]`
                                                 IsBusy=`chat.IsUpdatingConfiguration`
                                                 Changed+=`setting => ApplyConfigurationAsync(setting)` />
                    </Border>
                }
            </WrapPanel>
            <ScrollViewer Grid.Row=2 VerticalScrollMode=Auto VerticalScrollBarVisibility=Auto
                          HorizontalScrollMode=Disabled HorizontalScrollBarVisibility=Disabled>
                <StackPanel Spacing=`KitchenMetrics.CompactGap` Padding=`KitchenMetrics.CardInsets`>
                    <LoadingState Label="Opening chat session…" IsActive=`chat.IsOpeningSession`
                                  Visibility=`Vis(chat.IsOpeningSession)` />
                    <InlineError Message=`state.ErrorMessage ?? ""`
                                 Visibility=`Vis(state.ErrorMessage is not null)` />
                    <InlineError Message=`chat.ErrorMessage ?? ""`
                                 Visibility=`Vis(chat.ErrorMessage is not null)` />
                    <Button Content="Retry" AutomationProperties.AutomationId="ChatSessionRetry"
                            HorizontalAlignment=Left
                            Visibility=`Vis((state.ErrorMessage is not null || chat.ErrorMessage is not null)
                                && Shell.SelectedChatSessionId is not null)`
                            @Click+=`await ActivateAsync(CancellationToken.None)` />
                    <InlineError Message=`chat.ActionError ?? ""`
                                 Visibility=`Vis(chat.ActionError is not null)` />
                    <TextBlock Text="This chat session is not available for this order."
                               Visibility=`Vis(chat.SelectedSession is null
                                   && !chat.IsOpeningSession
                                   && chat.ErrorMessage is null
                                   && state.ErrorMessage is null)` />
                    <StackPanel Spacing=`KitchenMetrics.SectionGap`
                                Visibility=`Vis(chat.SelectedSession is not null && chat.SelectedTranscript is not null)`>
                        foreach (var message in `chat.SelectedTranscript is { } transcript ? (IEnumerable<ChatTimelineItem>)transcript.Messages.Reactive : Array.Empty<ChatTimelineItem>()`; `message.Id`) {
                            if (`message.Speaker == "Status"`) {
                                <ChatTurnDivider Text=`message.Text` />
                            } else {
                                if (`message.Tool is not null`) {
                                    <ChatToolActivityCard Activity=`message.Tool!` />
                                } else {
                                    <ChatMessageBubble Speaker=`message.Speaker` Text=`message.Text`
                                                       AutomationPrefix=`$"ChatMessage_{message.Id}"` />
                                }
                            }
                        }
                        foreach (var permission in `chat.SelectedTranscript is { } transcript ? (IEnumerable<ChatPermissionRequest>)transcript.Permissions.Reactive : Array.Empty<ChatPermissionRequest>()`; `permission.RequestId`) {
                            <ChatPermissionCard Request=`permission`
                                                CanRespond=`chat.SelectedSession?.Capabilities.PermissionResponse == true`
                                                OptionChosen+=`RespondToPermissionAsync` />
                        }
                        foreach (var question in `chat.SelectedTranscript is { } transcript ? (IEnumerable<ChatQuestionView>)transcript.Questions.Reactive : Array.Empty<ChatQuestionView>()`; `question.Request.RequestId`) {
                            <ChatQuestionCard Question=`question`
                                              CanRespond=`chat.SelectedSession?.Capabilities.StructuredQuestionResponse == true`
                                              OptionToggled+=`ToggleQuestionOptionAsync`
                                              SubmitRequested+=`RespondToQuestionAsync` />
                        }
                    </StackPanel>
                    <TextBlock Text="Finished orders are read-only. CodeKitchen does not store chat transcripts."
                               Visibility=`Vis(!chat.CanCreateSessions && chat.SelectedSession is not null)` />
                </StackPanel>
            </ScrollViewer>
            <Border Grid.Row=3 BorderBrush=`theme.Divider.Value`
                    BorderThickness=`new Thickness(0,1,0,0)`
                    Padding=`new Thickness(0,KitchenMetrics.ControlGap,0,0)`
                    Visibility=`Vis(chat.CanCreateSessions && chat.SelectedSession is not null)`>
                <Grid ColumnSpacing=`KitchenMetrics.ControlGap` ColumnDefinitions=<>
                    <ColumnDefinition />
                    <ColumnDefinition Width=Auto />
                </>>
                    <TextBox Header="Message" PlaceholderText="Ask the agent to work on this order"
                             AutomationProperties.Name="Message"
                             AutomationProperties.AutomationId="ChatPrompt"
                             AcceptsReturn=true TextWrapping=Wrap MinHeight=80 MaxHeight=160
                             Text<=>`chat.PromptDraft`
                             IsEnabled=`chat.CanSendPrompt && !chat.IsSending` />
                    <Button Grid.Column=1 Content="Send"
                            AutomationProperties.AutomationId="ChatSendPrompt"
                            IsEnabled=`chat.CanSendPrompt && !chat.IsSending`
                            VerticalAlignment=Bottom @Click+=`await SendChatPromptAsync()` />
                </Grid>
            </Border>
        </Grid>
    </root>
    """)]
public sealed partial class ChatSessionPage : IQuickMarkupComponent<UIElement>
{
    private OrderDetailsState state = null!;
    private OrderChatState chat = null!;
    private KitchenShellState Shell = null!;
    private KitchenTheme theme = KitchenTheme.Global;

    public event Func<KitchenRouteRequest, Task>? NavigationRequested;

    [QuickMarkupConstructor]
    private void Ctor(
        OrderDetailsState orderState,
        OrderChatState orderChat,
        KitchenShellState shell)
    {
        state = orderState;
        chat = orderChat;
        Shell = shell;
        Init(orderState, orderChat, shell);
    }

    public async Task ActivateAsync(CancellationToken ct)
    {
        if (Shell.SelectedOrderNumber is not { } orderNumber)
        {
            return;
        }

        await state.LoadAsync(orderNumber, ct);
        if (state.SetupRequired || state.Detail is null)
        {
            return;
        }

        await chat.LoadOrderAsync(
            orderNumber,
            state.Detail.Status == OrderStatus.Active,
            ct);

        if (Shell.SelectedChatSessionId is { } sessionId)
        {
            await chat.SelectSessionAsync(sessionId, ct);
        }
        else
        {
            chat.ActionError = "Choose a chat session from the order page.";
        }
    }

    private static Visibility Vis(bool condition) =>
        condition ? Visibility.Visible : Visibility.Collapsed;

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

    private static string SessionRestoreText(ChatCapabilities capabilities) =>
        capabilities.SessionResume
            ? "Not history-restorable. The agent may resume its context, but earlier messages cannot be replayed. CodeKitchen does not store transcripts."
            : "Not history-restorable. This session cannot be restored after its agent connection closes. CodeKitchen does not store transcripts.";

    private Task ToggleQuestionOptionAsync(ChatQuestionRequest request, string fieldId, string option)
    {
        chat.ToggleQuestionOption(request, fieldId, option);
        return Task.CompletedTask;
    }

    private Task BackToOrderAsync() =>
        RequestNavigationAsync(KitchenPage.Order, Shell.SelectedOrderNumber);

    private Task SendChatPromptAsync() => chat.SendPromptAsync(CancellationToken.None);

    private Task CancelChatTurnAsync() => chat.CancelTurnAsync(CancellationToken.None);

    private Task ApplyConfigurationAsync(ChatConfigurationSetting setting) =>
        chat.SetConfigurationOptionAsync(setting.Id, setting.Value, CancellationToken.None);

    private Task RespondToPermissionAsync(ChatPermissionRequest request, string optionId) =>
        chat.RespondToPermissionAsync(request, optionId, CancellationToken.None);

    private Task RespondToQuestionAsync(ChatQuestionRequest request) =>
        chat.RespondToQuestionAsync(request, CancellationToken.None);

    private Task RequestNavigationAsync(KitchenPage page, long? orderNumber) =>
        NavigationRequested is { } navigate
            ? navigate(new KitchenRouteRequest(page, orderNumber))
            : Task.CompletedTask;
}
