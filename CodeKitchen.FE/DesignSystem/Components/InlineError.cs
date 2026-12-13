using CodeKitchen.FE.DesignSystem;

namespace CodeKitchen.FE.DesignSystem.Components;

[QuickMarkup("""
    using CodeKitchen.FE.DesignSystem;
    required string Message;
    string? Detail;
    <root>
        <StackPanel Spacing=`KitchenMetrics.InlineGap` MaxWidth=`KitchenMetrics.ContentMaxWidth`>
            <TextBlock Text=`Message` Foreground=`theme.Critical.Value` TextWrapping=Wrap />
            if (`Detail is not null`) {
                <TextBlock Text=`Detail` Foreground=`theme.SecondaryText.Value`
                           TextWrapping=Wrap />
            }
        </StackPanel>
    </root>
    """)]
public sealed partial class InlineError : IQuickMarkupComponent<UIElement>
{
    private KitchenTheme theme = KitchenTheme.Global;
}
