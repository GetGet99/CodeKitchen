using CodeKitchen.FE.DesignSystem.Components;
using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Features.Chat.Components;

[QuickMarkup("""
    required ChatSessionSummary Session;
    <root>
        <Button HorizontalContentAlignment=Left
                AutomationProperties.AutomationId=`$"ChatSession_{Session.Id}"`
                AutomationProperties.Name=`RowAccessibleName(Session)`
                @Click+=`await RequestOpenAsync(Session.Id)`>
            <StackPanel Spacing=`KitchenMetrics.InlineGap`>
                <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.ControlGap`>
                    <TextBlock Text=`Session.Title` FontWeight=`FontWeights.SemiBold` TextWrapping=Wrap />
                    <TextBlock Text=`Session.AgentProfileName` VerticalAlignment=Center
                               Foreground=`theme.SecondaryText.Value` />
                </StackPanel>
                <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.ControlGap`>
                    <ChatSessionStatusLabel Status=`Session.Status` />
                    <TextBlock Text=`FormatTime(Session.UpdatedAt)` VerticalAlignment=Center
                               Foreground=`theme.SecondaryText.Value` />
                    if (`!Session.Capabilities.SessionHistoryReplay`) {
                        <StatusLabel Label="Not history-restorable" Tone=`StatusTone.Caution`
                                     Icon=`Symbol.Important` />
                    }
                </StackPanel>
            </StackPanel>
        </Button>
    </root>
    """)]
public sealed partial class ChatSessionRow : IQuickMarkupComponent<UIElement>
{
    private KitchenTheme theme = KitchenTheme.Global;

    public event Func<string, Task>? OpenRequested;

    internal static string FormatTime(DateTimeOffset at) => at.ToLocalTime().ToString("g");

    private static string RowAccessibleName(ChatSessionSummary session)
    {
        var restore = ChatComposerPresentation.RestoreCautionText(session.Capabilities);
        var status = ChatStatusPresentation.For(session.Status).Label;
        return restore is null
            ? $"{session.Title}, {session.AgentProfileName}, {status}"
            : $"{session.Title}, {session.AgentProfileName}, {status}. {restore}";
    }

    private Task RequestOpenAsync(string sessionId) =>
        OpenRequested is { } open ? open(sessionId) : Task.CompletedTask;
}
