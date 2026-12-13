using CodeKitchen.FE.DesignSystem;

namespace CodeKitchen.FE.DesignSystem.Components;

[QuickMarkup("""
    using CodeKitchen.FE.DesignSystem;
    required string Label;
    bool IsActive = true;
    <root>
        <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.ControlGap`
                    VerticalAlignment=Center>
            <ProgressRing IsActive<=>`IsActive`
                          Width=`KitchenMetrics.LoadingIndicatorSize`
                          Height=`KitchenMetrics.LoadingIndicatorSize`
                          AutomationProperties.Name=`Label` />
            <TextBlock Text=`Label` VerticalAlignment=Center />
        </StackPanel>
    </root>
    """)]
public sealed partial class LoadingState : IQuickMarkupComponent<UIElement>;
