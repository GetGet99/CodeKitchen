using CodeKitchen.Contracts.Agents;

namespace CodeKitchen.FE.Features.Chat.Components;

[QuickMarkup("""
    required ChatToolActivity Activity;
    <root>
        <StackPanel HorizontalAlignment=Stretch>
            toolExpander = <Expander AutomationProperties.AutomationId=`$"ChatTool_{Activity.ToolCallId}"`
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
                        if (`HasToolSummary(Activity) && HasToolContent(Activity)`) {
                            <Border BorderBrush=`theme.Divider.Value` BorderThickness=`new Thickness(0,1,0,0)` />
                        }
                        if (`HasToolContent(Activity)`) {
                            <ScrollViewer HorizontalScrollMode=Auto HorizontalScrollBarVisibility=Auto
                                          VerticalScrollMode=Disabled VerticalScrollBarVisibility=Disabled>
                                <TextBlock Text=`Activity.DisplayContent ?? ""`
                                           FontFamily=`new FontFamily("Consolas")`
                                           TextWrapping=NoWrap
                                           IsTextSelectionEnabled=true
                                           HorizontalAlignment=Left TextAlignment=Left />
                            </ScrollViewer>
                        }
                        if (`HasToolSummary(Activity) || HasToolContent(Activity)`) {
                            <Border BorderBrush=`theme.Divider.Value` BorderThickness=`new Thickness(0,1,0,0)` />
                        }
                        <StackPanel Spacing=`KitchenMetrics.InlineGap`>
                            <TextBlock Text="Technical details" FontWeight=`FontWeights.SemiBold`
                                       FontSize=11 Foreground=`theme.SecondaryText.Value` />
                            <TextBlock Text=`ChatToolActivityHeader.TechnicalDetails(Activity)`
                                       FontSize=11 Foreground=`theme.SecondaryText.Value`
                                       TextWrapping=Wrap />
                        </StackPanel>
                    </StackPanel>
                </Expander>
        </StackPanel>
    </root>
    """)]
public sealed partial class ChatToolActivityCard : IQuickMarkupComponent<UIElement>
{
    private KitchenTheme theme = KitchenTheme.Global;
    private ChatToolStatus _previousStatus;

    [QuickMarkupConstructor]
    private void Initialize()
    {
        Init();
        _previousStatus = Activity.Status;
        if (toolExpander is not null)
        {
            toolExpander.IsExpanded = Activity.Status == ChatToolStatus.Failed;
            ActivityProp.Watch(activity =>
            {
                if (toolExpander is not null
                    && activity.Status == ChatToolStatus.Failed
                    && _previousStatus != ChatToolStatus.Failed)
                {
                    toolExpander.IsExpanded = true;
                }

                _previousStatus = activity.Status;
            });
        }
    }

    private static bool HasToolSummary(ChatToolActivity activity) =>
        !string.IsNullOrWhiteSpace(activity.Summary);

    private static bool HasToolContent(ChatToolActivity activity) =>
        !string.IsNullOrWhiteSpace(activity.DisplayContent);
}
