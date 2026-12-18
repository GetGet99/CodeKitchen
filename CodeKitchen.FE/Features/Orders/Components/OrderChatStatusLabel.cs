using CodeKitchen.FE.Features.Chat;

namespace CodeKitchen.FE.Features.Orders.Components;

[QuickMarkup("""
    using CodeKitchen.FE.Features.Chat;
    required OrderChatStatus Status;
    <root>
        <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.IconTextGap`
                    AutomationProperties.Name=`Status.Explanation ?? StatusText(Status.Activity)`>
            if (`ChatStatusPresentation.For(Status.Activity).ShowProgress`) {
                <ProgressRing IsActive=true Width=`KitchenMetrics.ProgressIndicatorSize`
                              Height=`KitchenMetrics.ProgressIndicatorSize` />
                <TextBlock Text=`StatusText(Status.Activity)` VerticalAlignment=Center />
            } else {
                <StatusLabel Label=`Status.Activity == OrderChatActivity.Unknown && Status.Explanation is not null ? Status.Explanation : StatusText(Status.Activity)` Tone=`StatusToneFor(Status.Activity)`
                             Icon=`StatusIconFor(Status.Activity)` />
            }
            if (`Status.HasUnavailableSession && Status.Activity != OrderChatActivity.Unavailable`) {
                <StatusLabel Label=`Status.Explanation ?? "A chat session cannot be restored."`
                             Tone=`StatusTone.Caution` Icon=`Symbol.Important` />
            }
        </StackPanel>
    </root>
    """)]
public sealed partial class OrderChatStatusLabel : IQuickMarkupComponent<UIElement>
{
    private static string StatusText(OrderChatActivity activity) =>
        ChatStatusPresentation.For(activity).Label;

    private static StatusTone StatusToneFor(OrderChatActivity activity) =>
        ChatStatusPresentation.For(activity).Tone;

    private static Symbol StatusIconFor(OrderChatActivity activity) =>
        ChatStatusPresentation.For(activity).Symbol;
}
