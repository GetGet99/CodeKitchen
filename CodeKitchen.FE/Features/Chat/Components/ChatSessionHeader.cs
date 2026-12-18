using CodeKitchen.FE.DesignSystem.Components;
using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Features.Chat.Components;

[QuickMarkup("""
    required string OrderLabel;
    required string OrderTitle;
    required string SessionTitle;
    required string AgentProfileName;
    required ChatSessionStatus Status;
    ChatCapabilities? Capabilities;
    `IReadOnlyList<ChatSessionSummary>` Sessions = `Array.Empty<ChatSessionSummary>()`;
    ChatSessionSummary? SelectedSession;
    bool CanCreateSessions;
    bool IsPreparingSession;
    <root>
        <StackPanel Spacing=`KitchenMetrics.CompactGap`>
            <WrapPanel>
                <Button Content="← Back to order" AutomationProperties.AutomationId="ChatBackToOrder"
                        Margin=`new Thickness(0,0,KitchenMetrics.ControlGap,KitchenMetrics.CompactGap)`
                        @Click+=`await RequestBackAsync()` />
                <TextBlock Text=`OrderLabel` VerticalAlignment=Center
                           Margin=`new Thickness(0,0,KitchenMetrics.ControlGap,KitchenMetrics.CompactGap)`
                           Foreground=`theme.SecondaryText.Value` />
                <TextBlock Text=`OrderTitle` VerticalAlignment=Center TextTrimming=CharacterEllipsis
                           Margin=`new Thickness(0,0,KitchenMetrics.ControlGap,KitchenMetrics.CompactGap)` />
                <TextBlock Text=`AgentProfileName` VerticalAlignment=Center
                           Margin=`new Thickness(0,0,KitchenMetrics.ControlGap,KitchenMetrics.CompactGap)`
                           Foreground=`theme.SecondaryText.Value`
                           Visibility=`Vis(AgentProfileName.Length > 0)` />
                if (`CanCreateSessions`) {
                    <Button Content="New chat" AutomationProperties.AutomationId="ChatNewSessionButton"
                            Margin=`new Thickness(0,0,0,KitchenMetrics.CompactGap)`
                            IsEnabled=`!IsPreparingSession`
                            @Click+=`await RequestNewSessionAsync()` />
                }
            </WrapPanel>
            <WrapPanel>
                <TextBlock Text=`SessionTitle` FontSize=`KitchenMetrics.SectionTitleSize`
                           Margin=`new Thickness(0,0,KitchenMetrics.ControlGap,KitchenMetrics.CompactGap)`
                           FontWeight=`FontWeights.SemiBold` VerticalAlignment=Center />
                <ChatSessionStatusLabel Status=`Status` />
                if (`Sessions.Count > 0`) {
                    <ComboBox MinWidth=`KitchenMetrics.FormFieldWidth`
                              Margin=`new Thickness(KitchenMetrics.ControlGap,0,0,KitchenMetrics.CompactGap)`
                              ItemsSource=`Sessions`
                              SelectedItem=`SelectedSession`
                              SelectedItem+=>`selected => RequestSwitch(selected as ChatSessionSummary)`
                              AutomationProperties.AutomationId="ChatSessionSwitcher"
                              AutomationProperties.Name="Chat session"
                              ItemTemplate=template (ChatSessionSummary? session) {
                                  <TextBlock Text=`session?.Title ?? ""` />
                              } />
                }
            </WrapPanel>
            if (`RestoreText is not null`) {
                <StatusLabel Label=`RestoreText ?? ""` Tone=`StatusTone.Caution` Icon=`Symbol.Important` />
            }
        </StackPanel>
    </root>
    """)]
public sealed partial class ChatSessionHeader : IQuickMarkupComponent<UIElement>
{
    private KitchenTheme theme = KitchenTheme.Global;

    public event Func<Task>? BackRequested;

    public event Func<string, Task>? SessionSwitchRequested;

    public event Func<Task>? NewSessionRequested;

    private string? RestoreText => ChatComposerPresentation.RestoreCautionText(Capabilities);

    private static Visibility Vis(bool condition) =>
        condition ? Visibility.Visible : Visibility.Collapsed;

    private Task RequestBackAsync() =>
        BackRequested is { } back ? back() : Task.CompletedTask;

    private Task RequestNewSessionAsync() =>
        NewSessionRequested is { } create ? create() : Task.CompletedTask;

    private Task RequestSwitch(ChatSessionSummary? session)
    {
        if (session is null || session.Id == SelectedSession?.Id)
        {
            return Task.CompletedTask;
        }

        return SessionSwitchRequested is { } switcher
            ? switcher(session.Id)
            : Task.CompletedTask;
    }
}
