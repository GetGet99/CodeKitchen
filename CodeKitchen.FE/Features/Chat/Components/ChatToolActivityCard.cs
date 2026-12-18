using CodeKitchen.Contracts.Agents;

namespace CodeKitchen.FE.Features.Chat.Components;

[QuickMarkup("""
    required ChatToolActivity Activity;
    <root>
        <StackPanel HorizontalAlignment=Stretch>
            if (`HasActivityDetails(Activity)`) {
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
                            <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.CompactGap`>
                                <Button Content="Copy" Padding=`KitchenMetrics.IconActionPadding`
                                        ToolTipService.ToolTip="Copy tool output"
                                        AutomationProperties.Name="Copy tool output"
                                        AutomationProperties.AutomationId=`$"ChatToolCopy_{Activity.ToolCallId}"`
                                        @Click+=`await RequestCopyAsync(Activity)` />
                            </StackPanel>
                            <ScrollViewer HorizontalScrollMode=Auto HorizontalScrollBarVisibility=Auto
                                          VerticalScrollMode=Disabled VerticalScrollBarVisibility=Disabled>
                                <TextBlock Text=`Activity.DisplayContent ?? ""`
                                           FontFamily=`new FontFamily("Consolas")`
                                           TextWrapping=NoWrap
                                           IsTextSelectionEnabled=true
                                           HorizontalAlignment=Left TextAlignment=Left />
                            </ScrollViewer>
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
    private KitchenTheme theme = KitchenTheme.Global;
    private ChatToolStatus _previousStatus;

    public event Func<ChatToolActivity, Task>? CopyRequested;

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

    private static bool HasActivityDetails(ChatToolActivity activity) =>
        HasToolSummary(activity) || HasToolContent(activity);

    private static bool HasToolSummary(ChatToolActivity activity) =>
        !string.IsNullOrWhiteSpace(activity.Summary);

    private static bool HasToolContent(ChatToolActivity activity) =>
        !string.IsNullOrWhiteSpace(activity.DisplayContent);

    private Task RequestCopyAsync(ChatToolActivity activity) =>
        CopyRequested is { } copy ? copy(activity) : Task.CompletedTask;
}
