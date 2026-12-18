using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Gallery.Sections;

[QuickMarkup("""
    <root>
        <StackPanel Spacing=`KitchenMetrics.SectionGap` MaxWidth=`KitchenMetrics.ContentMaxWidth`>
            <PageHeading Title="Chat"
                         Description="Tool activity for every kind and status, configuration pickers, markdown, and the transcript timeline." />
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="Chat tool activity — every kind and status" />
                <TextBlock Text="Expanded details, plain rows, and title/name fallback cases are all represented. Expanders expand locally." TextWrapping=Wrap Foreground=`theme.SecondaryText.Value` />
                foreach (var activity in `ToolActivities`; `activity.ToolCallId`) {
                    <ChatToolActivityCard Activity=`activity` />
                }
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="ChatConfigurationPicker — idle and busy" />
                <TextBlock Text="Capability on: the picker is shown for a session whose summary has AgentConfigurationOptions enabled." TextWrapping=Wrap Foreground=`theme.SecondaryText.Value` />
                <WrapPanel Visibility=`Vis(CapableSession.Capabilities.AgentConfigurationOptions)`>
                    <ChatConfigurationPicker Option=`IdleOption` IsBusy=false Changed+=`OnConfigurationChangedAsync` />
                </WrapPanel>
                <ChatConfigurationPicker Option=`BusyOption` IsBusy=true Changed+=`OnConfigurationChangedAsync` />
                <TextBlock Text="Capability off: the picker is hidden for a session whose summary has AgentConfigurationOptions disabled."
                           TextWrapping=Wrap Foreground=`theme.SecondaryText.Value`
                           Visibility=`Vis(!IncapableSession.Capabilities.AgentConfigurationOptions)` />
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="ChatMarkdownText" />
                <ChatMarkdownText Markdown=`GallerySampleData.MarkdownSample` AutomationPrefix="GalleryChat" />
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="Transcript timeline — messages, turns, tools" />
                <StackPanel Spacing=`KitchenMetrics.CompactGap`>
                    foreach (var message in `Transcript.Messages.Reactive`; `message.Id`) {
                        if (`message.Speaker == "Status"`) {
                            <ChatTurnDivider Text=`message.Text` />
                        } else {
                            if (`message.Tool is not null`) {
                                <ChatToolActivityCard Activity=`message.Tool!` />
                            } else {
                                <ChatMessageBubble Speaker=`message.Speaker` Text=`message.Text`
                                                   AutomationPrefix=`$"GalleryChatMessage_{message.Id}"` />
                            }
                        }
                    }
                </StackPanel>
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="Permission and question requests — answerable" />
                foreach (var permission in `Transcript.Permissions.Reactive`; `permission.RequestId`) {
                    <ChatPermissionCard Request=`permission` CanRespond=true OptionChosen+=`OnPermissionAsync` />
                }
                foreach (var question in `Transcript.Questions.Reactive`; `question.Request.RequestId`) {
                    <ChatQuestionCard Question=`question` CanRespond=true
                                      OptionToggled+=`OnQuestionToggleAsync`
                                      SubmitRequested+=`OnQuestionSubmitAsync` />
                }
            </StackPanel>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <SectionHeading Title="Permission and question requests — capability off" />
                <ChatPermissionCard Request=`OffPermission` CanRespond=false OptionChosen+=`OnPermissionAsync` />
                <ChatQuestionCard Question=`OffQuestionView` CanRespond=false
                                  OptionToggled+=`OnQuestionToggleAsync`
                                  SubmitRequested+=`OnQuestionSubmitAsync` />
            </StackPanel>
        </StackPanel>
    </root>
    """)]
public sealed partial class ChatSection : IQuickMarkupComponent<UIElement>
{
    private KitchenTheme theme = KitchenTheme.Global;
    private GalleryEventLog log = null!;

    private readonly IReadOnlyList<ChatToolActivity> ToolActivities = GallerySampleData.ToolActivities();
    private readonly ChatConfigurationOption IdleOption = GallerySampleData.ConfigurationOption();
    private readonly ChatConfigurationOption BusyOption = GallerySampleData.ConfigurationOption("model-busy");
    private readonly ChatSessionSummary CapableSession = GallerySampleData.SessionSummary(true);
    private readonly ChatSessionSummary IncapableSession = GallerySampleData.SessionSummary(false);
    private readonly ChatTranscript Transcript = GallerySampleData.CreateTranscript();
    private readonly ChatPermissionRequest OffPermission = GallerySampleData.PermissionRequest("gallery-permission-off");
    private readonly ChatQuestionView OffQuestionView = GallerySampleData.QuestionView("gallery-question-off");

    [QuickMarkupConstructor]
    private void Ctor(GalleryEventLog galleryLog)
    {
        log = galleryLog;
        Init(galleryLog);
    }

    private static Visibility Vis(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;

    private Task OnConfigurationChangedAsync(ChatConfigurationSetting setting)
    {
        log.Add($"Chat.ConfigurationChanged {setting.Id}='{setting.Value}'");
        return Task.CompletedTask;
    }

    private Task OnPermissionAsync(ChatPermissionRequest request, string optionId)
    {
        log.Add($"Chat.PermissionChosen {request.RequestId} option='{optionId}'");
        return Task.CompletedTask;
    }

    private Task OnQuestionToggleAsync(ChatQuestionRequest request, string fieldId, string option)
    {
        Transcript.ToggleQuestionOption(request, fieldId, option);
        log.Add($"Chat.QuestionOptionToggled {request.RequestId} field='{fieldId}' option='{option}'");
        return Task.CompletedTask;
    }

    private Task OnQuestionSubmitAsync(ChatQuestionRequest request)
    {
        log.Add($"Chat.QuestionSubmitted {request.RequestId}");
        return Task.CompletedTask;
    }
}
