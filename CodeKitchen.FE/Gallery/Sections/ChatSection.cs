using CodeKitchen.FE.Features.Chat;
using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Gallery.Sections;

[QuickMarkup("""
    using CodeKitchen.FE.Features.Chat;
    string? ConfigurationSampleError;
    <root>
        <StackPanel Spacing=`KitchenMetrics.SectionGap` MaxWidth=`KitchenMetrics.ChatContentMaxWidth`>
            <PageHeading Title="Chat"
                         Description="Session status chrome, headers, composer, recovery, request cards, messages, markdown, the crossed tool matrix, and configuration pickers." />
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="ChatSessionStatusLabel — every session status" />
                foreach (var status in `SessionStatuses`; `status`) {
                    <ChatSessionStatusLabel Status=`status` />
                }
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="ChatSessionHeader — every status and restore variant" />
                foreach (var session in `HeaderSamples`; `session.Id`) {
                    <ChatSessionHeader OrderLabel="#201"
                                       OrderTitle="Gallery order"
                                       SessionTitle=`session.Title`
                                       AgentProfileName=`session.AgentProfileName`
                                       Status=`session.Status`
                                       Capabilities=`session.Capabilities`
                                       Sessions=`HeaderSamples`
                                       SelectedSession=`session`
                                       CanCreateSessions=true
                                       BackRequested+=`OnBackAsync`
                                       SessionSwitchRequested+=`OnSwitchAsync`
                                       NewSessionRequested+=`OnNewSessionAsync` />
                }
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="ChatComposer — enabled, disabled reasons, Stop" />
                foreach (var sample in `ComposerSamples`; `sample.Label`) {
                    <TextBlock Text=`sample.Label` Foreground=`theme.SecondaryText.Value` />
                    <ChatComposer PlaceholderText="Ask Gallery agent about this order…"
                                  CanSend=`ChatComposerPresentation.IsComposerEnabled(sample.Reason)`
                                  IsSending=`sample.Reason == ChatComposerDisabledReason.Sending`
                                  DisabledReason=`ComposerDisabledText(sample.Reason)`
                                  Caption=`ComposerCaption(sample.Reason)`
                                  ErrorText=`sample.ErrorText`
                                  ShowStop=`sample.ShowStop`
                                  StopEnabled=`sample.StopEnabled`
                                  StopUnavailableReason=`sample.StopReason`
                                  SendRequested+=`OnSendAsync`
                                  StopRequested+=`OnStopAsync` />
                }
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="ChatRecoveryPanel — interrupted and unavailable" />
                <ChatRecoveryPanel Status=`ChatSessionStatus.Interrupted`
                                   RetryRequested+=`OnRetryAsync` NewChatRequested+=`OnNewSessionAsync` />
                <ChatRecoveryPanel Status=`ChatSessionStatus.Unavailable`
                                   RetryRequested+=`OnRetryAsync` NewChatRequested+=`OnNewSessionAsync` />
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="Messages — user, agent, pending, streaming" />
                <ChatMessageBubble Speaker="You" Text="Gallery sample user message."
                                   TimeText="3:04 AM" IsPending=false IsStreaming=false
                                   AutomationPrefix="GalleryChatMessageUser" />
                <ChatMessageBubble Speaker="You" Text="Gallery pending user message."
                                   TimeText="3:05 AM" IsPending=true IsStreaming=false
                                   AutomationPrefix="GalleryChatMessagePending" />
                <ChatMessageBubble Speaker="Gallery agent" Text="Gallery streaming agent reply"
                                   TimeText="3:06 AM" IsPending=false IsStreaming=true
                                   AutomationPrefix="GalleryChatMessageStreaming" />
                <ChatMessageBubble Speaker="Gallery agent" Text="Gallery agent reply."
                                   TimeText="3:07 AM" IsPending=false IsStreaming=false
                                   AutomationPrefix="GalleryChatMessageAgent" />
                <EmptyState Title="No messages yet"
                            Message="Send a message below to ask the agent about this order." />
                <TextBlock Text="Earlier messages are no longer shown." Foreground=`theme.SecondaryText.Value` />
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="Turn dividers — every outcome" />
                foreach (var turnStatus in `TurnStatuses`; `turnStatus`) {
                    <ChatTurnDivider Status=`turnStatus`
                                     Text=`ChatTurnDivider.DefaultText(turnStatus)`
                                     TimeText="3:04 AM" />
                }
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="ChatMarkdownText — tables, tasks, nesting, code" />
                <ChatMarkdownText Markdown=`GallerySampleData.MarkdownSample` AutomationPrefix="GalleryChat" />
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="Chat tool activity — full kind × status matrix" />
                <TextBlock Text="Every activity exposes technical details on expansion; failed samples carry content and start expanded."
                           TextWrapping=Wrap Foreground=`theme.SecondaryText.Value` />
                foreach (var activity in `ToolActivities`; `activity.ToolCallId`) {
                    <ChatToolActivityCard Activity=`activity` />
                }
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="Transcript timeline — chronological messages, turns, tools, requests" />
                <StackPanel Spacing=`KitchenMetrics.CompactGap`>
                    foreach (var item in `Transcript.Items.Reactive`; `item.Id`) {
                        if (`item is ChatTextItem`) {
                            <ChatMessageBubble Speaker=`((ChatTextItem)item).SpeakerName` Text=`((ChatTextItem)item).Text`
                                               TimeText=`FormatTime(((ChatTextItem)item).At)`
                                               IsPending=`((ChatTextItem)item).IsPending`
                                               IsStreaming=`!((ChatTextItem)item).IsComplete && ((ChatTextItem)item).Role == ChatMessageRole.Agent`
                                               AutomationPrefix=`$"GalleryChatMessage_{((ChatTextItem)item).Id}"` />
                        } else if (`item is ChatToolItem`) {
                            <ChatToolActivityCard Activity=`((ChatToolItem)item).Activity` />
                        } else if (`item is ChatTurnItem`) {
                            <ChatTurnDivider Status=`((ChatTurnItem)item).Status`
                                             Text=`((ChatTurnItem)item).Message ?? ChatTurnDivider.DefaultText(((ChatTurnItem)item).Status)`
                                             TimeText=`FormatTime(((ChatTurnItem)item).At)` />
                        } else if (`item is ChatPermissionItem`) {
                            <ChatPermissionCard Item=`((ChatPermissionItem)item)` CanRespond=true OptionChosen+=`OnPermissionAsync` />
                        } else if (`item is ChatQuestionItem`) {
                            <ChatQuestionCard Item=`((ChatQuestionItem)item)` CanRespond=true
                                              OptionToggled+=`OnQuestionToggleAsync`
                                              SubmitRequested+=`OnQuestionSubmitAsync` />
                        }
                    }
                </StackPanel>
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="Permission cards — prominence, zero options, long text, resolved" />
                <ChatPermissionCard Item=`ManyPermission` CanRespond=true OptionChosen+=`OnPermissionAsync` />
                <ChatPermissionCard Item=`ZeroPermission` CanRespond=true OptionChosen+=`OnPermissionAsync` />
                <ChatPermissionCard Item=`LongPermission` CanRespond=true OptionChosen+=`OnPermissionAsync` />
                <ChatPermissionCard Item=`ResolvedPermission` CanRespond=true OptionChosen+=`OnPermissionAsync` />
                <SectionHeading Title="Permission and question cards — capability off" />
                <ChatPermissionCard Item=`PendingPermission` CanRespond=false OptionChosen+=`OnPermissionAsync` />
                <ChatQuestionCard Item=`PendingQuestion` CanRespond=false
                                  OptionToggled+=`OnQuestionToggleAsync` SubmitRequested+=`OnQuestionSubmitAsync` />
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="Question cards — unselected, partial, selected, resolved" />
                <ChatQuestionCard Item=`PendingQuestion` CanRespond=true
                                  OptionToggled+=`OnQuestionToggleAsync` SubmitRequested+=`OnQuestionSubmitAsync` />
                <ChatQuestionCard Item=`PartialQuestion` CanRespond=true
                                  OptionToggled+=`OnQuestionToggleAsync` SubmitRequested+=`OnQuestionSubmitAsync` />
                <ChatQuestionCard Item=`SelectedQuestion` CanRespond=true
                                  OptionToggled+=`OnQuestionToggleAsync` SubmitRequested+=`OnQuestionSubmitAsync` />
                <ChatQuestionCard Item=`ResolvedQuestion` CanRespond=true
                                  OptionToggled+=`OnQuestionToggleAsync` SubmitRequested+=`OnQuestionSubmitAsync` />
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="NewChatSessionForm" />
                <NewChatSessionForm Profiles=`GalleryProfiles` SelectedProfile=`GalleryProfile`
                                    RestoreWarning="Gallery sample: earlier messages cannot be replayed in this session." />
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="ChatConfigurationPicker — idle, applying, retry" />
                <TextBlock Text="Capability on: selecting a value applies it immediately. A failed change can be retried."
                           TextWrapping=Wrap Foreground=`theme.SecondaryText.Value` />
                <WrapPanel Visibility=`Vis(CapableSession.Capabilities.AgentConfigurationOptions)`>
                    <ChatConfigurationPicker Option=`IdleOption` IsBusy=false IsApplying=false
                                             Changed+=`OnConfigurationChangedAsync` />
                </WrapPanel>
                <ChatConfigurationPicker Option=`BusyOption` IsBusy=true IsApplying=true
                                         Changed+=`OnConfigurationChangedAsync` />
                <ChatConfigurationPicker Option=`RetryOption` IsBusy=false IsApplying=false
                                         ErrorText=`ConfigurationSampleError`
                                         Changed+=`OnConfigurationRetrySampleAsync` />
                <TextBlock Text="Capability off: the picker is hidden for a session whose summary has AgentConfigurationOptions disabled."
                           TextWrapping=Wrap Foreground=`theme.SecondaryText.Value`
                           Visibility=`Vis(!IncapableSession.Capabilities.AgentConfigurationOptions)` />
            </StackPanel>
        </StackPanel>
    </root>
    """)]
public sealed partial class ChatSection : IQuickMarkupComponent<UIElement>
{
    private KitchenTheme theme = KitchenTheme.Global;
    private GalleryEventLog log = null!;
    private bool _retrySampleFailed;

    private sealed record ComposerSample(
        string Label,
        ChatComposerDisabledReason Reason,
        bool ShowStop = false,
        bool StopEnabled = false,
        string? StopReason = null,
        string? ErrorText = null);

    private readonly IReadOnlyList<ChatToolActivity> ToolActivities = GallerySampleData.ToolActivities();
    private readonly IReadOnlyList<ChatSessionStatus> SessionStatuses = Enum.GetValues<ChatSessionStatus>();
    private readonly IReadOnlyList<ChatTurnStatus> TurnStatuses = Enum.GetValues<ChatTurnStatus>();
    private readonly IReadOnlyList<ChatSessionSummary> HeaderSamples =
    [
        .. GallerySampleData.SessionStatusSamples(),
        GallerySampleData.SessionWithStatus(ChatSessionStatus.Idle, "resume-only", historyReplay: false, resume: true),
        GallerySampleData.SessionWithStatus(ChatSessionStatus.Idle, "neither", historyReplay: false, resume: false)
    ];
    private readonly IReadOnlyList<ComposerSample> ComposerSamples =
    [
        new("Enabled", ChatComposerDisabledReason.Enabled),
        new("Failed — sending retries", ChatComposerDisabledReason.FailedRetry),
        new("Creating", ChatComposerDisabledReason.Starting),
        new("Working with Stop", ChatComposerDisabledReason.Working, ShowStop: true, StopEnabled: true),
        new("NeedsPermission", ChatComposerDisabledReason.PermissionNeeded),
        new("NeedsQuestion — Stop unavailable", ChatComposerDisabledReason.QuestionNeeded, ShowStop: true, StopReason: "Answer the question to stop the turn"),
        new("Interrupted", ChatComposerDisabledReason.Interrupted),
        new("Unavailable", ChatComposerDisabledReason.Unavailable),
        new("Closed", ChatComposerDisabledReason.Closed),
        new("Finished order", ChatComposerDisabledReason.ReadOnlyFinished),
        new("Sending", ChatComposerDisabledReason.Sending),
        new("Send failed — draft kept", ChatComposerDisabledReason.Enabled, ErrorText: "Gallery sample: the message could not be sent.")
    ];
    private readonly ChatConfigurationOption IdleOption = GallerySampleData.ConfigurationOption();
    private readonly ChatConfigurationOption BusyOption = GallerySampleData.ConfigurationOption("model-busy");
    private readonly ChatConfigurationOption RetryOption = GallerySampleData.ConfigurationOption("model-retry");
    private readonly ChatSessionSummary CapableSession = GallerySampleData.SessionSummary(true);
    private readonly ChatSessionSummary IncapableSession = GallerySampleData.SessionSummary(false);
    private readonly ChatTranscript Transcript = GallerySampleData.CreateTranscript();
    private readonly ChatPermissionItem PendingPermission = GallerySampleData.PendingPermissionItem();
    private readonly ChatPermissionItem ManyPermission = GallerySampleData.ManyOptionsPermissionItem();
    private readonly ChatPermissionItem ZeroPermission = GallerySampleData.ZeroOptionsPermissionItem();
    private readonly ChatPermissionItem LongPermission = GallerySampleData.LongPermissionItem();
    private readonly ChatPermissionItem ResolvedPermission = GallerySampleData.ResolvedPermissionItem();
    private readonly ChatQuestionItem PendingQuestion = GallerySampleData.PendingQuestionItem();
    private readonly ChatQuestionItem PartialQuestion = GallerySampleData.PartialQuestionItem();
    private readonly ChatQuestionItem SelectedQuestion = GallerySampleData.SelectedQuestionItem();
    private readonly ChatQuestionItem ResolvedQuestion = GallerySampleData.ResolvedQuestionItem();
    private readonly IReadOnlyList<AgentProfile> GalleryProfiles = GallerySampleData.AgentProfiles();
    private readonly AgentProfile GalleryProfile = GallerySampleData.AgentProfiles()[0];

    [QuickMarkupConstructor]
    private void Ctor(GalleryEventLog galleryLog)
    {
        log = galleryLog;
        Init(galleryLog);
    }

    private static Visibility Vis(bool condition) =>
        condition ? Visibility.Visible : Visibility.Collapsed;

    private static string FormatTime(DateTimeOffset at) => at.ToLocalTime().ToString("t");

    private static string? ComposerDisabledText(ChatComposerDisabledReason reason) =>
        ChatComposerPresentation.IsComposerEnabled(reason)
            ? null
            : ChatComposerPresentation.ComposerReasonText(reason);

    private static string? ComposerCaption(ChatComposerDisabledReason reason) =>
        reason == ChatComposerDisabledReason.FailedRetry
            ? ChatComposerPresentation.ComposerReasonText(reason)
            : null;

    private Task OnBackAsync()
    {
        log.Add("Chat.BackRequested");
        return Task.CompletedTask;
    }

    private Task OnSwitchAsync(string sessionId)
    {
        log.Add($"Chat.SessionSwitchRequested '{sessionId}'");
        return Task.CompletedTask;
    }

    private Task OnNewSessionAsync()
    {
        log.Add("Chat.NewSessionRequested");
        return Task.CompletedTask;
    }

    private Task OnRetryAsync()
    {
        log.Add("Chat.RetryRequested");
        return Task.CompletedTask;
    }

    private Task OnSendAsync()
    {
        log.Add("Chat.SendRequested");
        return Task.CompletedTask;
    }

    private Task OnStopAsync()
    {
        log.Add("Chat.StopRequested");
        return Task.CompletedTask;
    }

    private Task<bool> OnConfigurationChangedAsync(ChatConfigurationSetting setting)
    {
        log.Add($"Chat.ConfigurationChanged {setting.Id}='{setting.Value}'");
        return Task.FromResult(true);
    }

    private Task<bool> OnConfigurationRetrySampleAsync(ChatConfigurationSetting setting)
    {
        log.Add($"Chat.ConfigurationChanged {setting.Id}='{setting.Value}'");
        if (!_retrySampleFailed)
        {
            _retrySampleFailed = true;
            ConfigurationSampleError = "Gallery sample: the configuration change failed. Retry to apply it.";
            return Task.FromResult(false);
        }

        ConfigurationSampleError = null;
        return Task.FromResult(true);
    }

    private Task OnPermissionAsync(string requestId, string optionId)
    {
        log.Add($"Chat.PermissionChosen {requestId} option='{optionId}'");
        return Task.CompletedTask;
    }

    private Task OnQuestionToggleAsync(string requestId, string fieldId, string option)
    {
        Transcript.ToggleQuestionOption(requestId, fieldId, option);
        log.Add($"Chat.QuestionOptionToggled {requestId} field='{fieldId}' option='{option}'");
        return Task.CompletedTask;
    }

    private Task OnQuestionSubmitAsync(string requestId)
    {
        log.Add($"Chat.QuestionSubmitted {requestId}");
        return Task.CompletedTask;
    }
}
