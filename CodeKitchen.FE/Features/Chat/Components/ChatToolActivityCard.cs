using CodeKitchen.Contracts.Agents;

namespace CodeKitchen.FE.Features.Chat.Components;

[QuickMarkup("""
    required ChatToolActivity Activity;
    <root>
        <StackPanel HorizontalAlignment=Stretch>
            if (`HasActivityDetails(Activity)`) {
                <Expander AutomationProperties.AutomationId=`$"ChatTool_{Activity.ToolCallId}"`
                          AutomationProperties.Name=`ChatToolActivityHeader.AccessibilityName(Activity)`
                          HorizontalAlignment=Stretch
                          HorizontalContentAlignment=Stretch
                          Header=<ChatToolActivityHeader Activity=`Activity` />>
                    <StackPanel Margin=`new Thickness(0,KitchenMetrics.CompactGap,0,KitchenMetrics.CompactGap)`
                                Spacing=`KitchenMetrics.InlineGap`
                                HorizontalAlignment=Stretch>
                        if (`HasToolSummary(Activity)`) {
                            <TextBlock Text=`Activity.Summary ?? ""` TextWrapping=Wrap
                                       HorizontalAlignment=Stretch TextAlignment=Left />
                        }
                        if (`HasToolContent(Activity)`) {
                            <TextBlock Text=`Activity.DisplayContent ?? ""` TextWrapping=Wrap
                                       IsTextSelectionEnabled=true
                                       HorizontalAlignment=Stretch TextAlignment=Left />
                        }
                    </StackPanel>
                </Expander>
            } else {
                <ChatToolActivityHeader Activity=`Activity` />
            }
        </StackPanel>
    </root>
    """)]
public sealed partial class ChatToolActivityCard : IQuickMarkupComponent<UIElement>
{
    private static bool HasActivityDetails(ChatToolActivity activity) =>
        HasToolSummary(activity) || HasToolContent(activity);

    private static bool HasToolSummary(ChatToolActivity activity) =>
        !string.IsNullOrWhiteSpace(activity.Summary);

    private static bool HasToolContent(ChatToolActivity activity) =>
        !string.IsNullOrWhiteSpace(activity.DisplayContent);
}
