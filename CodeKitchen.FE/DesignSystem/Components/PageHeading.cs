using CodeKitchen.FE.DesignSystem;

namespace CodeKitchen.FE.DesignSystem.Components;

[QuickMarkup("""
    using CodeKitchen.FE.DesignSystem;
    required string Title;
    string? Description;
    <root>
        <StackPanel Spacing=`KitchenMetrics.CompactGap`>
            <TextBlock Text=`Title` FontSize=`KitchenMetrics.PageTitleSize`
                       FontWeight=`FontWeights.SemiBold` />
            if (`Description is not null`) {
                <TextBlock Text=`Description` Foreground=`theme.SecondaryText.Value`
                           TextWrapping=Wrap />
            }
        </StackPanel>
    </root>
    """)]
public sealed partial class PageHeading : IQuickMarkupComponent<UIElement>
{
    private KitchenTheme theme = KitchenTheme.Global;
}
