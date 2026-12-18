using CodeKitchen.FE.Features.Chat;
using CodeKitchen.FE.Features.Chat.Components;
using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Pages.Order;

[QuickMarkup("""
    using CodeKitchen.FE.Features.Chat;
    bool StickToBottom = true;
    bool ShowJumpToLatest;
    <root>
        <Grid RowDefinitions=<>
            <RowDefinition Height=Auto />
            <RowDefinition Height=Auto />
            <RowDefinition Height=Auto />
            <RowDefinition />
            <RowDefinition Height=Auto />
        </>>
            <Border Grid.Row=0 MaxWidth=`KitchenMetrics.ChatContentMaxWidth` HorizontalAlignment=Center>
            <ChatSessionHeader
                               OrderLabel=`$"#{Shell.SelectedOrderNumber.GetValueOrDefault():D3}"`
                               OrderTitle=`state.Detail?.Title ?? ""`
                               SessionTitle=`chat.SelectedSession?.Title ?? "Chat session"`
                               AgentProfileName=`chat.SelectedSession?.AgentProfileName ?? ""`
                               Status=`chat.SelectedSession?.Status ?? ChatSessionStatus.Idle`
                               Capabilities=`chat.SelectedSession?.Capabilities`
                               Sessions=`chat.Sessions`
                               SelectedSession=`chat.SelectedSession`
                               CanCreateSessions=`chat.CanCreateSessions`
                               IsPreparingSession=`chat.IsPreparingSession`
                               BackRequested+=`BackToOrderAsync`
                               SessionSwitchRequested+=`SwitchSessionAsync`
                               NewSessionRequested+=`CreateChatSessionAsync` />
            </Border>
            <StackPanel Grid.Row=1 Margin=`new Thickness(0,KitchenMetrics.CompactGap,0,0)`
                        MaxWidth=`KitchenMetrics.ChatContentMaxWidth` HorizontalAlignment=Center>
                <WrapPanel Visibility=`Vis(chat.CanCreateSessions
                    && chat.SelectedSession?.Capabilities.AgentConfigurationOptions == true
                    && chat.ConfigurationOptions.Reactive.Count > 0)`>
                    foreach (var optionIndex in `Enumerable.Range(0, chat.ConfigurationOptions.Reactive.Count)`; `optionIndex`) {
                        <Border Margin=`new Thickness(0,0,KitchenMetrics.ControlGap,KitchenMetrics.CompactGap)`>
                            <ChatConfigurationPicker Option=`chat.ConfigurationOptions[optionIndex]`
                                                     IsBusy=`chat.ApplyingConfigurationId == chat.ConfigurationOptions[optionIndex].Id`
                                                     Changed+=`setting => ApplyConfigurationAsync(setting)` />
                        </Border>
                    }
                </WrapPanel>
                <InlineError Message=`chat.ConfigurationError ?? ""`
                             Visibility=`Vis(chat.ConfigurationError is not null)` />
            </StackPanel>
            <StackPanel Grid.Row=2 Spacing=`KitchenMetrics.CompactGap`
                        Margin=`new Thickness(0,KitchenMetrics.CompactGap,0,0)`
                        MaxWidth=`KitchenMetrics.ChatContentMaxWidth` HorizontalAlignment=Center>
                if (`chat.SelectedSession?.Status is ChatSessionStatus.Interrupted or ChatSessionStatus.Unavailable`) {
                    <ChatRecoveryPanel Status=`chat.SelectedSession!.Status`
                                       RetryRequested+=`RetrySelectedSessionAsync`
                                       NewChatRequested+=`CreateChatSessionAsync` />
                }
                <InlineError Message=`state.ErrorMessage ?? ""`
                             Visibility=`Vis(state.ErrorMessage is not null)` />
                <InlineError Message=`chat.ErrorMessage ?? ""`
                             Visibility=`Vis(chat.ErrorMessage is not null)` />
                <InlineError Message=`chat.ActionError ?? ""`
                             Visibility=`Vis(chat.ActionError is not null)` />
                <Button Content="Retry" AutomationProperties.AutomationId="ChatLoadRetry"
                        HorizontalAlignment=Left
                        Visibility=`Vis((state.ErrorMessage is not null || chat.ErrorMessage is not null)
                            && Shell.SelectedChatSessionId is not null)`
                        @Click+=`await ActivateAsync(CancellationToken.None)` />
            </StackPanel>
            transcriptScroll = <ScrollViewer Grid.Row=3 VerticalScrollMode=Auto VerticalScrollBarVisibility=Auto
                          AutomationProperties.AutomationId="ChatTranscriptScroll"
                          HorizontalScrollMode=Disabled HorizontalScrollBarVisibility=Disabled>
                <StackPanel Spacing=`KitchenMetrics.SectionGap` Padding=`KitchenMetrics.CardInsets`
                            MaxWidth=`KitchenMetrics.ChatContentMaxWidth` HorizontalAlignment=Center>
                    <LoadingState Label="Opening chat session…" IsActive=`chat.IsOpeningSession`
                                  Visibility=`Vis(chat.IsOpeningSession)` />
                    <TextBlock Text="Earlier messages are no longer shown."
                               Foreground=`theme.SecondaryText.Value`
                               Visibility=`Vis(chat.SelectedTranscript?.IsTruncated == true)` />
                    if (`chat.SelectedSession is not null && !chat.IsOpeningSession && chat.SelectedTranscript is not null`) {
                        if (`chat.SelectedTranscript!.Items.Reactive.Count == 0`) {
                            <EmptyState Title="No messages yet"
                                        Message="Send a message below to ask the agent about this order." />
                        } else {
                            foreach (var item in `chat.SelectedTranscript!.Items.Reactive`; `item.Id`) {
                                if (`item is ChatTextItem`) {
                                    <ChatMessageBubble Speaker=`((ChatTextItem)item).SpeakerName` Text=`((ChatTextItem)item).Text`
                                                       TimeText=`FormatTime(((ChatTextItem)item).At)`
                                                       IsPending=`((ChatTextItem)item).IsPending`
                                                       IsStreaming=`!((ChatTextItem)item).IsComplete && ((ChatTextItem)item).Role == ChatMessageRole.Agent`
                                                       AutomationPrefix=`$"ChatMessage_{((ChatTextItem)item).Id}"` />
                                } else if (`item is ChatToolItem`) {
                                    <ChatToolActivityCard Activity=`((ChatToolItem)item).Activity`
                                                          CopyRequested+=`CopyToolContentAsync` />
                                } else if (`item is ChatTurnItem`) {
                                    <ChatTurnDivider Status=`((ChatTurnItem)item).Status`
                                                     Text=`((ChatTurnItem)item).Message ?? ChatTurnDivider.DefaultText(((ChatTurnItem)item).Status)`
                                                     TimeText=`FormatTime(((ChatTurnItem)item).At)` />
                                } else if (`item is ChatPermissionItem`) {
                                    <ChatPermissionCard Item=`((ChatPermissionItem)item)`
                                                        CanRespond=`chat.SelectedSession?.Capabilities.PermissionResponse == true`
                                                        OptionChosen+=`RespondToPermissionAsync` />
                                } else if (`item is ChatQuestionItem`) {
                                    <ChatQuestionCard Item=`((ChatQuestionItem)item)`
                                                      CanRespond=`chat.SelectedSession?.Capabilities.StructuredQuestionResponse == true`
                                                      OptionToggled+=`ToggleQuestionOptionAsync`
                                                      SubmitRequested+=`RespondToQuestionAsync` />
                                }
                            }
                            if (`ShowInProgress()`) {
                                <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.ControlGap`
                                            HorizontalAlignment=Left>
                                    <ProgressRing IsActive=true Width=`KitchenMetrics.ProgressIndicatorSize`
                                                  Height=`KitchenMetrics.ProgressIndicatorSize` />
                                    <TextBlock Text="Agent is working…" VerticalAlignment=Center
                                               Foreground=`theme.SecondaryText.Value` />
                                </StackPanel>
                            }
                        }
                    } else if (`chat.SelectedSession is null && !chat.IsOpeningSession && chat.ErrorMessage is null && state.ErrorMessage is null`) {
                        <EmptyState Title="No chat session selected"
                                    Message="Choose a chat session from the order page." />
                    }
                </StackPanel>
            </ScrollViewer>
            <StackPanel Grid.Row=4 Spacing=`KitchenMetrics.CompactGap`
                        Margin=`new Thickness(0,KitchenMetrics.CompactGap,0,0)`
                        MaxWidth=`KitchenMetrics.ChatContentMaxWidth` HorizontalAlignment=Center
                        Visibility=`Vis(chat.SelectedSession is not null)`>
                <Button Content="Jump to latest" AutomationProperties.AutomationId="ChatJumpToLatest"
                        HorizontalAlignment=Center
                        Visibility=`Vis(ShowJumpToLatest)`
                        @Click+=`await JumpToLatestAsync()` />
                <InlineError Message="The last turn failed. Sending a new message retries the turn."
                             Visibility=`Vis(chat.SelectedSession?.Status == ChatSessionStatus.Failed)` />
                composer = <ChatComposer PromptDraft<=>`chat.PromptDraft`
                                         PlaceholderText=`PlaceholderFor()`
                                         CanSend=`chat.CanSendPrompt`
                                         IsSending=`chat.IsSending`
                                         DisabledReason=`ComposerDisabledReasonText()`
                                         Caption=`ComposerCaptionText()`
                                         ErrorText=`chat.ComposerError`
                                         ShowStop=`chat.StopPresentation != ChatStopPresentation.Hidden`
                                         StopEnabled=`chat.StopPresentation == ChatStopPresentation.Available`
                                         StopUnavailableReason=`ChatComposerPresentation.StopUnavailableReason(chat.StopPresentation)`
                                         SendRequested+=`SendChatPromptAsync`
                                         StopRequested+=`CancelChatTurnAsync` />
            </StackPanel>
        </Grid>
    </root>
    """)]
public sealed partial class ChatSessionPage : IQuickMarkupComponent<UIElement>
{
    private OrderDetailsState state = null!;
    private OrderChatState chat = null!;
    private KitchenShellState Shell = null!;
    private WindowDialogService dialogs = null!;
    private ToastsState toasts = null!;
    private KitchenTheme theme = KitchenTheme.Global;

    private ChatTranscript? _watchedTranscript;
    private bool _programmaticScroll;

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
        Init(orderState, orderChat, shell, windowDialogs, toastState);
        if (transcriptScroll is not null)
        {
            transcriptScroll.ViewChanged += OnTranscriptViewChanged;
        }

        chat.SelectedTranscriptProp.Watch(transcript => AttachTranscript(transcript));
        AttachTranscript(chat.SelectedTranscript);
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
            chat.ErrorMessage = "Choose a chat session from the order page.";
        }

        StickToBottom = true;
        ShowJumpToLatest = false;
        AttachTranscript(chat.SelectedTranscript);
        QueueScrollToBottom();
    }

    private static Visibility Vis(bool condition) =>
        condition ? Visibility.Visible : Visibility.Collapsed;

    private static string FormatTime(DateTimeOffset at) => at.ToLocalTime().ToString("t");

    private string PlaceholderFor()
    {
        var profile = chat.SelectedSession?.AgentProfileName;
        return string.IsNullOrWhiteSpace(profile)
            ? "Ask the agent about this order…"
            : $"Ask {profile} about this order…";
    }

    private string? ComposerDisabledReasonText()
    {
        var reason = chat.ComposerDisabledReason;
        return ChatComposerPresentation.IsComposerEnabled(reason)
            ? null
            : ChatComposerPresentation.ComposerReasonText(reason);
    }

    private string? ComposerCaptionText()
    {
        var reason = chat.ComposerDisabledReason;
        return reason == ChatComposerDisabledReason.FailedRetry
            ? ChatComposerPresentation.ComposerReasonText(reason)
            : null;
    }

    private bool ShowInProgress()
    {
        if (chat.SelectedSession?.Status != ChatSessionStatus.Working
            || chat.SelectedTranscript is not { } transcript)
        {
            return false;
        }

        return transcript.Items.Count == 0
            || transcript.Items[^1] is ChatTurnItem { Status: ChatTurnStatus.Started };
    }

    private void AttachTranscript(ChatTranscript? transcript)
    {
        if (ReferenceEquals(_watchedTranscript, transcript))
        {
            return;
        }

        if (_watchedTranscript is not null)
        {
            _watchedTranscript.Items.CollectionChanged -= OnTranscriptItemsChanged;
        }

        _watchedTranscript = transcript;
        if (transcript is not null)
        {
            transcript.Items.CollectionChanged += OnTranscriptItemsChanged;
            if (StickToBottom)
            {
                QueueScrollToBottom();
            }
        }
    }

    private void OnTranscriptItemsChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs args)
    {
        var arrivedRequest = args.NewItems?.OfType<ChatTimelineItem>().Any(item => item is
            ChatPermissionItem { State: ChatRequestState.Pending }
            or ChatQuestionItem { State: ChatRequestState.Pending }) == true;
        if (arrivedRequest)
        {
            StickToBottom = true;
            ShowJumpToLatest = false;
            QueueScrollToBottom();
            return;
        }

        if (StickToBottom)
        {
            QueueScrollToBottom();
        }
        else if (_watchedTranscript is { Items.Count: > 0 })
        {
            ShowJumpToLatest = true;
        }
    }

    private void OnTranscriptViewChanged(object? sender, object e)
    {
        if (_programmaticScroll || transcriptScroll is not { } scroll)
        {
            return;
        }

        var distanceFromBottom = scroll.ExtentHeight - scroll.ViewportHeight - scroll.VerticalOffset;
        if (distanceFromBottom <= 48)
        {
            StickToBottom = true;
            ShowJumpToLatest = false;
        }
        else
        {
            StickToBottom = false;
            ShowJumpToLatest = scroll.ExtentHeight > scroll.ViewportHeight;
        }
    }

    private void QueueScrollToBottom()
    {
        var scroll = transcriptScroll;
        if (scroll is null)
        {
            return;
        }

        scroll.DispatcherQueue?.TryEnqueue(() =>
        {
            _programmaticScroll = true;
            try
            {
                scroll.ChangeView(0, scroll.ScrollableHeight, null, true);
            }
            finally
            {
                _programmaticScroll = false;
            }
        });
    }

    private Task JumpToLatestAsync()
    {
        StickToBottom = true;
        ShowJumpToLatest = false;
        QueueScrollToBottom();
        return Task.CompletedTask;
    }

    private Task ToggleQuestionOptionAsync(string requestId, string fieldId, string option)
    {
        chat.ToggleQuestionOption(requestId, fieldId, option);
        return Task.CompletedTask;
    }

    private Task BackToOrderAsync() =>
        RequestNavigationAsync(KitchenPage.Order, Shell.SelectedOrderNumber);

    private async Task SwitchSessionAsync(string sessionId)
    {
        Shell.SetRoute(KitchenPage.ChatSession, Shell.SelectedOrderNumber, sessionId);
        await chat.SelectSessionAsync(sessionId, CancellationToken.None);
        StickToBottom = true;
        ShowJumpToLatest = false;
        AttachTranscript(chat.SelectedTranscript);
        QueueScrollToBottom();
    }

    private async Task RetrySelectedSessionAsync()
    {
        if (chat.SelectedSession is { } session)
        {
            await SwitchSessionAsync(session.Id);
        }
    }

    private async Task CreateChatSessionAsync()
    {
        var preparation = await chat.PrepareNewSessionAsync(CancellationToken.None);
        if (!preparation.IsSuccess || preparation.Value is not { } prepared || prepared.RestoreWarning is not { } warning)
        {
            if (preparation.IsSuccess)
            {
                await CompleteCreateAsync(true);
            }

            return;
        }

        var dialog = new ContentDialog
        {
            Title = "Chat history cannot be restored",
            Content = new NewChatSessionForm(
                chat.Profiles,
                chat.SelectedProfile,
                warning).MarkupNode,
            PrimaryButtonText = "Continue",
            SecondaryButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Secondary
        };
        AutomationProperties.SetAutomationId(dialog, "ChatRestoreWarning");
        bool accepted;
        try
        {
            accepted = await dialogs.ShowAsync(dialog) == ContentDialogResult.Primary;
        }
        catch
        {
            await chat.CancelPreparationAsync(CancellationToken.None);
            throw;
        }

        if (!accepted)
        {
            await chat.CancelPreparationAsync(CancellationToken.None);
            return;
        }

        await CompleteCreateAsync(accepted);
    }

    private async Task CompleteCreateAsync(bool accepted)
    {
        if (await chat.CreatePreparedSessionAsync(accepted, CancellationToken.None))
        {
            toasts.Add("Chat session created.");
            if (chat.SelectedSession is { } session && Shell.SelectedOrderNumber is { } orderNumber)
            {
                Shell.SetRoute(KitchenPage.ChatSession, orderNumber, session.Id);
            }

            StickToBottom = true;
            ShowJumpToLatest = false;
            AttachTranscript(chat.SelectedTranscript);
            QueueScrollToBottom();
        }
    }

    private async Task SendChatPromptAsync()
    {
        if (await chat.SendPromptAsync(CancellationToken.None))
        {
            StickToBottom = true;
            ShowJumpToLatest = false;
            QueueScrollToBottom();
        }
    }

    private Task CancelChatTurnAsync() => chat.CancelTurnAsync(CancellationToken.None);

    private Task ApplyConfigurationAsync(ChatConfigurationSetting setting) =>
        chat.SetConfigurationOptionAsync(setting.Id, setting.Value, CancellationToken.None);

    private async Task RespondToPermissionAsync(string requestId, string optionId)
    {
        await chat.RespondToPermissionAsync(requestId, optionId, CancellationToken.None);
        ReturnFocusToComposerWhenUsable();
    }

    private async Task RespondToQuestionAsync(string requestId)
    {
        await chat.RespondToQuestionAsync(requestId, CancellationToken.None);
        ReturnFocusToComposerWhenUsable();
    }

    private void ReturnFocusToComposerWhenUsable()
    {
        if (chat.CanSendPrompt)
        {
            composer?.FocusInput();
        }
    }

    private Task CopyToolContentAsync(ChatToolActivity activity)
    {
        var content = activity.DisplayContent;
        if (!string.IsNullOrWhiteSpace(content))
        {
            var package = new Windows.ApplicationModel.DataTransfer.DataPackage();
            package.SetText(content);
            Windows.ApplicationModel.DataTransfer.Clipboard.SetContent(package);
        }

        return Task.CompletedTask;
    }

    private Task RequestNavigationAsync(KitchenPage page, long? orderNumber) =>
        NavigationRequested is { } navigate
            ? navigate(new KitchenRouteRequest(page, orderNumber))
            : Task.CompletedTask;
}
