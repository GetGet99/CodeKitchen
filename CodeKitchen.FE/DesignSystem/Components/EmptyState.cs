using CodeKitchen.FE.DesignSystem;

namespace CodeKitchen.FE.DesignSystem.Components;

[QuickMarkup("""
    using CodeKitchen.FE.DesignSystem;
    required string Title;
    required string Message;
    <root>
        <StackPanel HorizontalAlignment=Center VerticalAlignment=Center
                    Spacing=`KitchenMetrics.CompactGap` MaxWidth=480>
            <TextBlock Text=`Title` FontSize=`KitchenMetrics.SectionTitleSize`
                       FontWeight=`FontWeights.SemiBold` TextAlignment=Center />
            <TextBlock Text=`Message` Foreground=`theme.SecondaryText.Value`
                       TextWrapping=Wrap TextAlignment=Center />
        </StackPanel>
    </root>
    """)]
public sealed partial class EmptyState : IQuickMarkupComponent<UIElement>
{
    private KitchenTheme theme = KitchenTheme.Global;
}
