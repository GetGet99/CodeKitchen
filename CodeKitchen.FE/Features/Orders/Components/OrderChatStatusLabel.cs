namespace CodeKitchen.FE.Features.Orders.Components;

[QuickMarkup("""
    required OrderChatStatus Status;
    <root>
        <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.IconTextGap`
                    AutomationProperties.Name=`Status.Explanation ?? StatusText(Status.Activity)`>
            if (`Status.Activity == OrderChatActivity.Working`) {
                <ProgressRing IsActive=true Width=`KitchenMetrics.ProgressIndicatorSize`
                              Height=`KitchenMetrics.ProgressIndicatorSize` />
                <TextBlock Text="Working" VerticalAlignment=Center />
            } else {
                <StatusLabel Label=`Status.Activity == OrderChatActivity.Unknown && Status.Explanation is not null ? Status.Explanation : StatusText(Status.Activity)` Tone=`StatusToneFor(Status.Activity)`
                             Icon=`StatusIconFor(Status.Activity)` />
            }
            if (`Status.HasUnavailableSession`) {
                <StatusLabel Label=`Status.Explanation ?? "A chat session cannot be restored."`
                             Tone=`StatusTone.Caution` Icon=`Symbol.Important` />
            }
        </StackPanel>
    </root>
    """)]
public sealed partial class OrderChatStatusLabel : IQuickMarkupComponent<UIElement>
{
    private static string StatusText(OrderChatActivity activity) => activity switch
    {
        OrderChatActivity.Unknown => "Chat status unavailable",
        OrderChatActivity.NoSessions => "No chats",
        OrderChatActivity.SessionsIdle => "Sessions exist",
        OrderChatActivity.Completed => "Chat turn complete",
        OrderChatActivity.Working => "Working",
        OrderChatActivity.NeedsPermission => "Permission needed",
        OrderChatActivity.NeedsQuestion => "Question needed",
        _ => "Chat status unavailable"
    };

    private static StatusTone StatusToneFor(OrderChatActivity activity) => activity switch
    {
        OrderChatActivity.Completed => StatusTone.Success,
        OrderChatActivity.Working or OrderChatActivity.NeedsPermission or OrderChatActivity.NeedsQuestion =>
            StatusTone.Attention,
        OrderChatActivity.Unknown => StatusTone.Caution,
        _ => StatusTone.Neutral
    };

    private static Symbol StatusIconFor(OrderChatActivity activity) => activity switch
    {
        OrderChatActivity.NeedsQuestion => Symbol.Help,
        OrderChatActivity.NeedsPermission => Symbol.Permissions,
        OrderChatActivity.Completed => Symbol.CheckMark,
        OrderChatActivity.SessionsIdle or OrderChatActivity.NoSessions => Symbol.Message,
        OrderChatActivity.Unknown => Symbol.Important,
        _ => Symbol.Message
    };
}
