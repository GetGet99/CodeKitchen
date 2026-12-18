using CodeKitchen.FE.DesignSystem.Components;

namespace CodeKitchen.FE.Features.Chat.Components;

[QuickMarkup("""
    required ChatSessionStatus Status;
    <root>
        <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.IconTextGap`
                    AutomationProperties.Name=`ChatStatusPresentation.For(Status).Label`>
            if (`ChatStatusPresentation.For(Status).ShowProgress`) {
                <ProgressRing IsActive=true Width=`KitchenMetrics.ProgressIndicatorSize`
                              Height=`KitchenMetrics.ProgressIndicatorSize`
                              VerticalAlignment=Center />
                <TextBlock Text=`ChatStatusPresentation.For(Status).Label` VerticalAlignment=Center />
            } else {
                <StatusLabel Label=`ChatStatusPresentation.For(Status).Label`
                             Tone=`ChatStatusPresentation.For(Status).Tone`
                             Icon=`ChatStatusPresentation.For(Status).Symbol` />
            }
        </StackPanel>
    </root>
    """)]
public sealed partial class ChatSessionStatusLabel : IQuickMarkupComponent<UIElement>;
