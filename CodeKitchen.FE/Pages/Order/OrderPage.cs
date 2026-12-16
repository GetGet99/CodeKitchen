using CodeKitchen.FE;
using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Pages.Order;

[QuickMarkup("""
    using CodeKitchen.FE.Pages.Board;
    <root>
        <Grid RowDefinitions=<>
            <RowDefinition />
            <RowDefinition Height=Auto />
        </>>
            <ScrollViewer Grid.Row=0 VerticalScrollMode=Auto VerticalScrollBarVisibility=Auto
                          HorizontalScrollMode=Disabled HorizontalScrollBarVisibility=Disabled>
                <StackPanel Spacing=`KitchenMetrics.SectionGap` MaxWidth=760>
                <Button Content="← Back to board" AutomationProperties.AutomationId="OrderBack"
                        HorizontalAlignment=Left @Click+=`await RequestNavigationAsync(KitchenPage.Board, null)` />
                <LoadingState Label="Loading order…" IsActive=`state.IsLoading`
                              Visibility=`Vis(state.IsLoading)` />
                <InlineError Message=`state.ErrorMessage ?? ""` Visibility=`Vis(state.ErrorMessage is not null)` />
                <Button Content="Retry" AutomationProperties.AutomationId="OrderRetry"
                        HorizontalAlignment=Left
                        Visibility=`Vis(state.ErrorMessage is not null && Shell.SelectedOrderNumber is not null)`
                        @Click+=`await ActivateAsync(CancellationToken.None)` />
                <StackPanel Visibility=`Vis(state.Detail is not null)` Spacing=`KitchenMetrics.CompactGap`>
                    <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.ControlGap`>
                        <TextBlock Text=`$"#{state.Detail?.Number:D3}"` FontSize=24 FontWeight=`FontWeights.SemiBold` />
                        <OrderStatusLabel Status=`state.Detail?.Status ?? OrderStatus.Planned` />
                        <TextBlock Visibility=`Vis(state.Detail?.Bench is not null)`
                                   Text=`$"Bench {state.Detail?.Bench?.Number:D2}"` VerticalAlignment=Center
                                   Foreground=`theme.SecondaryText.Value` />
                    </StackPanel>
                    <TextBlock Text=`state.Detail?.Title ?? ""` FontSize=20 FontWeight=`FontWeights.SemiBold` TextWrapping=Wrap />
                    <TextBlock Visibility=`Vis(state.Detail?.BranchName is not null)`
                               Text=`$"Branch: {state.Detail?.BranchName}"` Foreground=`theme.SecondaryText.Value` />
                    <TextBlock Visibility=`Vis(state.Detail?.BaseRef is not null)`
                               Text=`$"Base: {state.Detail?.BaseRef}"` Foreground=`theme.SecondaryText.Value` />
                    <InlineError Message=`state.Detail?.Diagnostic ?? ""`
                                 Visibility=`Vis(state.Detail?.Diagnostic is not null)` />
                    <InlineError Message=`state.ActionError ?? ""` Visibility=`Vis(state.ActionError is not null)` />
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
                <StackPanel Visibility=`Vis(state.Detail is not null)` Spacing=`KitchenMetrics.SectionGap`
                            Margin=`new Thickness(0,KitchenMetrics.SectionGap,0,0)`>
                    <SectionHeading Title="Chat sessions" />
                    <LoadingState Label="Loading chat sessions…" IsActive=`chat.IsLoading`
                                  Visibility=`Vis(chat.IsLoading)` />
                    <InlineError Message=`chat.ErrorMessage ?? ""`
                                 Visibility=`Vis(chat.ErrorMessage is not null)` />
                    <Button Content="Retry chat load" AutomationProperties.AutomationId="ChatRetry"
                            HorizontalAlignment=Left
                            Visibility=`Vis(chat.ErrorMessage is not null && state.Detail is not null)`
                            @Click+=`await RetryChatAsync()` />
                    <TextBlock Visibility=`Vis(!chat.IsLoading && chat.ErrorMessage is null && chat.Sessions.Reactive.Count == 0)`
                               Text=`chat.CanCreateSessions ? "No chat sessions yet. Create one when you are ready to start agent work." : "No chat sessions were created for this order."`
                               TextWrapping=Wrap />
                    <StackPanel Spacing=`KitchenMetrics.CompactGap`
                                Visibility=`Vis(chat.Sessions.Reactive.Count > 0)`>
                        <TextBlock Text="Sessions" FontWeight=`FontWeights.SemiBold` />
                        <WrapPanel>
                            foreach (var session in `chat.Sessions.Reactive`; `session.Id`) {
                                <Button Content=`SessionDisplayText(session, chat.SelectedSession?.Id == session.Id)`
                                        Margin=`new Thickness(0,0,KitchenMetrics.CompactGap,KitchenMetrics.CompactGap)`
                                        AutomationProperties.AutomationId=`$"ChatSession_{session.Id}"`
                                        AutomationProperties.Name=`SessionDisplayText(session, chat.SelectedSession?.Id == session.Id)`
                                        @Click+=`await SelectChatSessionAsync(session.Id)` />
                            }
                        </WrapPanel>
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
                    <StackPanel Visibility=`Vis(chat.SelectedSession is not null)` Spacing=`KitchenMetrics.ControlGap`>
                        <LoadingState Label="Opening chat session…" IsActive=`chat.IsOpeningSession`
                                      Visibility=`Vis(chat.IsOpeningSession)` />
                        <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.ControlGap`>
                            <TextBlock Text=`chat.SelectedSession?.Title ?? ""`
                                       FontSize=`KitchenMetrics.SectionTitleSize`
                                       FontWeight=`FontWeights.SemiBold` />
                            <TextBlock Text=`chat.SelectedSession is null ? "" : SessionStatusText(chat.SelectedSession.Status)`
                                       VerticalAlignment=Center />
                            <Button Content="Stop turn" AutomationProperties.AutomationId="ChatCancelTurn"
                                    Visibility=`Vis(chat.CanCancelTurn)` @Click+=`await CancelChatTurnAsync()` />
                        </StackPanel>
                        <TextBlock Text=`SelectedCapabilitiesText(chat.SelectedSession?.Capabilities)`
                                   Foreground=`theme.SecondaryText.Value`
                                   Visibility=`Vis(chat.SelectedSession is not null)` TextWrapping=Wrap />
                        <TextBlock Text=`chat.SelectedSession is { } selected ? SessionRestoreText(selected.Capabilities) : ""`
                                   TextWrapping=Wrap
                                   Visibility=`Vis(chat.SelectedSession is { } selected && !selected.Capabilities.SessionHistoryReplay)` />
                        <StackPanel Spacing=`KitchenMetrics.CompactGap`
                                    Visibility=`Vis(chat.SelectedTranscript is not null)`>
                            foreach (var message in `chat.SelectedTranscript is { } transcript ? (IEnumerable<ChatTimelineItem>)transcript.Messages.Reactive : Array.Empty<ChatTimelineItem>()`; `message.Id`) {
                                if (`message.Tool is not null`) {
                                    <Expander Header=`ToolHeader(message.Tool!)`
                                              AutomationProperties.AutomationId=`$"ChatTool_{message.Tool!.ToolCallId}"`
                                              AutomationProperties.Name=`ToolHeader(message.Tool!)`
                                              HorizontalAlignment=Left>
                                        <Border Padding=`KitchenMetrics.CardInsets`
                                                Background=`theme.InformationSurface.Value`
                                                BorderBrush=`theme.InformationStroke.Value` BorderThickness=1
                                                CornerRadius=`KitchenMetrics.InformationCornerRadius`
                                                MaxWidth=`KitchenMetrics.ContentMaxWidth`>
                                            <StackPanel Spacing=`KitchenMetrics.InlineGap`>
                                                if (`HasToolSummary(message)`) {
                                                    <TextBlock Text=`ToolSummary(message)` TextWrapping=Wrap />
                                                }
                                                if (`HasToolContent(message)`) {
                                                    <TextBlock Text=`ToolContent(message)` TextWrapping=Wrap
                                                               IsTextSelectionEnabled=true />
                                                }
                                            </StackPanel>
                                        </Border>
                                    </Expander>
                                } else {
                                    <Border Padding=`KitchenMetrics.CardInsets`
                                            Background=`theme.InformationSurface.Value`
                                            BorderBrush=`theme.InformationStroke.Value` BorderThickness=1
                                            CornerRadius=`KitchenMetrics.InformationCornerRadius`
                                            MaxWidth=`KitchenMetrics.ContentMaxWidth`
                                            HorizontalAlignment=Left>
                                        <StackPanel Spacing=`KitchenMetrics.InlineGap`>
                                            <TextBlock Text=`message.Speaker` FontWeight=`FontWeights.SemiBold` />
                                            <ChatMarkdownText Markdown=`message.Text`
                                                              AutomationPrefix=`$"ChatMessage_{message.Id}"` />
                                        </StackPanel>
                                    </Border>
                                }
                            }
                            foreach (var permission in `chat.SelectedTranscript is { } transcript ? (IEnumerable<ChatPermissionRequest>)transcript.Permissions.Reactive : Array.Empty<ChatPermissionRequest>()`; `permission.RequestId`) {
                                if (`chat.SelectedSession?.Capabilities.PermissionResponse == true`) {
                                    <StackPanel Spacing=`KitchenMetrics.CompactGap` MaxWidth=`KitchenMetrics.ContentMaxWidth`>
                                        <TextBlock Text=`permission.Title` FontWeight=`FontWeights.SemiBold` TextWrapping=Wrap />
                                        <TextBlock Text=`permission.Description ?? ""` TextWrapping=Wrap />
                        <StackPanel Spacing=`KitchenMetrics.CompactGap`>
                                            foreach (var option in `permission.Options`; `option.Id`) {
                                                <Button Content=`option.Label`
                                                        AutomationProperties.AutomationId=`$"ChatPermission_{permission.RequestId}_{option.Id}"`
                                                        @Click+=`await RespondToPermissionAsync(permission, option.Id)` />
                                            }
                                        </StackPanel>
                                    </StackPanel>
                                } else {
                                    <TextBlock Text=`$"{permission.Title} · This client cannot answer this permission request."`
                                               TextWrapping=Wrap />
                                }
                            }
                            foreach (var question in `chat.SelectedTranscript is { } transcript ? (IEnumerable<ChatQuestionView>)transcript.Questions.Reactive : Array.Empty<ChatQuestionView>()`; `question.Request.RequestId`) {
                                if (`chat.SelectedSession?.Capabilities.StructuredQuestionResponse == true`) {
                                    <StackPanel Spacing=`KitchenMetrics.CompactGap` MaxWidth=`KitchenMetrics.ContentMaxWidth`>
                                        <TextBlock Text=`question.Request.Title` FontWeight=`FontWeights.SemiBold` />
                                        foreach (var field in `question.Request.Fields`; `field.Id`) {
                                            <StackPanel Spacing=`KitchenMetrics.InlineGap`>
                                                <TextBlock Text=`field.Prompt` TextWrapping=Wrap />
                                                <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.CompactGap`>
                                                    foreach (var option in `field.Options`; `option`) {
                                                        <Button Content=`QuestionOptionText(question, field.Id, option)`
                                                                AutomationProperties.AutomationId=`$"ChatQuestion_{question.Request.RequestId}_{field.Id}_{option}"`
                                                                @Click+=`chat.ToggleQuestionOption(question.Request, field.Id, option)` />
                                                    }
                                                </StackPanel>
                                            </StackPanel>
                                        }
                                        <Button Content="Submit answers"
                                                AutomationProperties.AutomationId=`$"ChatQuestionSubmit_{question.Request.RequestId}"`
                                                @Click+=`await RespondToQuestionAsync(question.Request)` />
                                    </StackPanel>
                                } else {
                                    <TextBlock Text=`question.Request.Title` TextWrapping=Wrap />
                                }
                            }
                        </StackPanel>
                    </StackPanel>
                    <TextBlock Text="Finished orders are read-only. CodeKitchen does not store chat transcripts."
                               Visibility=`Vis(!chat.CanCreateSessions && chat.SelectedSession is not null)` />
                </StackPanel>
                </StackPanel>
            </ScrollViewer>
            <Border Grid.Row=1 BorderBrush=`theme.Divider.Value`
                    BorderThickness=`new Thickness(0,1,0,0)`
                    Padding=`new Thickness(0,KitchenMetrics.SectionGap,0,0)`
                    Visibility=`Vis(chat.CanCreateSessions && chat.SelectedSession is not null)`>
                <StackPanel MaxWidth=760 HorizontalAlignment=Center
                            Spacing=`KitchenMetrics.CompactGap`>
                    <TextBox Header="Message" PlaceholderText="Ask the agent to work on this order"
                             AutomationProperties.Name="Message"
                             AutomationProperties.AutomationId="ChatPrompt"
                             AcceptsReturn=true TextWrapping=Wrap MinHeight=80
                             Text<=>`chat.PromptDraft` IsEnabled=`chat.CanSendPrompt && !chat.IsSending` />
                    <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.ControlGap`>
                        <Button Content="Send" AutomationProperties.AutomationId="ChatSendPrompt"
                                IsEnabled=`chat.CanSendPrompt && !chat.IsSending`
                                @Click+=`await SendChatPromptAsync()` />
                        <ProgressRing IsActive=`chat.IsSending`
                                      Width=`KitchenMetrics.ProgressIndicatorSize`
                                      Height=`KitchenMetrics.ProgressIndicatorSize` />
                    </StackPanel>
                </StackPanel>
            </Border>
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

    private static string SessionDisplayText(ChatSessionSummary session, bool selected)
    {
        var selection = selected ? "Selected · " : "";
        var restore = session.Capabilities.SessionHistoryReplay ? "" : " · Not history-restorable";
        return $"{selection}{session.Title} · {SessionStatusText(session.Status)} · {session.UpdatedAt.ToLocalTime():g}{restore}";
    }

    private static string ToolHeader(ChatToolActivity tool) =>
        $"{tool.Title} · {tool.Status}";

    private static bool HasToolSummary(ChatTimelineItem item) =>
        !string.IsNullOrWhiteSpace(item.Tool?.Summary);

    private static string ToolSummary(ChatTimelineItem item) =>
        item.Tool?.Summary ?? "";

    private static bool HasToolContent(ChatTimelineItem item) =>
        !string.IsNullOrWhiteSpace(item.Tool?.DisplayContent);

    private static string ToolContent(ChatTimelineItem item) =>
        item.Tool?.DisplayContent ?? "";

    private static string SessionRestoreText(ChatCapabilities capabilities) =>
        capabilities.SessionResume
            ? "Not history-restorable. The agent may resume its context, but earlier messages cannot be replayed. CodeKitchen does not store transcripts."
            : "Not history-restorable. This session cannot be restored after its agent connection closes. CodeKitchen does not store transcripts.";

    private static string QuestionOptionText(ChatQuestionView question, string fieldId, string option)
    {
        var selected = question.Answers.TryGetValue(fieldId, out var answers)
            && answers.Contains(option, StringComparer.Ordinal);
        return selected ? $"✓ {option}" : option;
    }

    private static string SelectedCapabilitiesText(ChatCapabilities? capabilities)
    {
        if (capabilities is null)
        {
            return "";
        }

        var supported = new List<string>();
        if (capabilities.SessionHistoryReplay)
        {
            supported.Add("History replay");
        }

        if (capabilities.SessionResume)
        {
            supported.Add("Context resume");
        }

        if (capabilities.TurnCancellation)
        {
            supported.Add("Turn cancellation");
        }

        if (capabilities.PermissionResponse)
        {
            supported.Add("Permission responses");
        }

        if (capabilities.StructuredQuestionResponse)
        {
            supported.Add("Structured questions");
        }

        if (capabilities.ImagePromptParts)
        {
            supported.Add("Image prompts");
        }

        if (capabilities.FilePromptParts)
        {
            supported.Add("File prompts");
        }

        if (capabilities.AgentConfigurationOptions)
        {
            supported.Add("Agent configuration");
        }

        return supported.Count == 0
            ? "No optional chat capabilities are available."
            : $"Capabilities: {string.Join(", ", supported)}.";
    }

    private async Task SelectChatSessionAsync(string sessionId) =>
        await chat.SelectSessionAsync(sessionId, CancellationToken.None);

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
        }
    }

    private Task SendChatPromptAsync() => chat.SendPromptAsync(CancellationToken.None);

    private Task RetryChatAsync() =>
        state.Detail is { } order
            ? chat.LoadOrderAsync(order.Number, order.Status == OrderStatus.Active, CancellationToken.None)
            : Task.CompletedTask;

    private Task CancelChatTurnAsync() => chat.CancelTurnAsync(CancellationToken.None);

    private Task RespondToPermissionAsync(ChatPermissionRequest request, string optionId) =>
        chat.RespondToPermissionAsync(request, optionId, CancellationToken.None);

    private Task RespondToQuestionAsync(ChatQuestionRequest request) =>
        chat.RespondToQuestionAsync(request, CancellationToken.None);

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
        NavigationRequested is { } navigate
            ? navigate(new KitchenRouteRequest(page, orderNumber))
            : Task.CompletedTask;
}
