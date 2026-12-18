namespace CodeKitchen.FE.Features.Chat.Components;

[QuickMarkup("""
    required string Text;
    <root>
        <StackPanel Margin=`new Thickness(0,KitchenMetrics.CompactGap,0,KitchenMetrics.CompactGap)`
                    Spacing=`KitchenMetrics.InlineGap`>
            <Border BorderBrush=`theme.Divider.Value`
                    BorderThickness=`new Thickness(0,1,0,0)` />
            <TextBlock Text=`Text` FontSize=11
                       Foreground=`theme.SecondaryText.Value`
                       HorizontalAlignment=Center
                       IsTextSelectionEnabled=true />
        </StackPanel>
    </root>
    """)]
public sealed partial class ChatTurnDivider : IQuickMarkupComponent<UIElement>
{
    private KitchenTheme theme = KitchenTheme.Global;
}
