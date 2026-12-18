namespace CodeKitchen.FE.Features.Chat.Components;

[QuickMarkup("""
    required string Speaker;
    required string Text;
    required string AutomationPrefix;
    <root>
        <Border Padding=`KitchenMetrics.CardInsets`
                Background=`theme.InformationSurface.Value`
                BorderBrush=`Speaker == "You" ? theme.Accent.Value : theme.InformationStroke.Value`
                BorderThickness=`Speaker == "You" ? new Thickness(1) : new Thickness(0)`
                CornerRadius=`KitchenMetrics.InformationCornerRadius`
                MaxWidth=`KitchenMetrics.ContentMaxWidth`
                HorizontalAlignment=`Speaker == "You" ? HorizontalAlignment.Right : HorizontalAlignment.Left`>
            <StackPanel Spacing=`KitchenMetrics.InlineGap`>
                <TextBlock Text=`Speaker`
                           Foreground=`Speaker == "You" ? theme.Accent.Value : theme.SecondaryText.Value`
                           FontSize=11 FontWeight=`FontWeights.SemiBold` />
                <ChatMarkdownText Markdown=`Text` AutomationPrefix=`AutomationPrefix` />
            </StackPanel>
        </Border>
    </root>
    """)]
public sealed partial class ChatMessageBubble : IQuickMarkupComponent<UIElement>
{
    private KitchenTheme theme = KitchenTheme.Global;
}
