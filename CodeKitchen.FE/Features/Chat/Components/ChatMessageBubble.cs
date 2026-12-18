namespace CodeKitchen.FE.Features.Chat.Components;

[QuickMarkup("""
    required string Speaker;
    required string Text;
    required string AutomationPrefix;
    required string TimeText;
    bool IsPending;
    bool IsStreaming;
    <root>
        <Border Padding=`KitchenMetrics.CardInsets`
                Background=`theme.InformationSurface.Value`
                BorderBrush=`Speaker == "You" ? theme.Accent.Value : theme.InformationStroke.Value`
                BorderThickness=`Speaker == "You" ? new Thickness(1) : new Thickness(0)`
                CornerRadius=`KitchenMetrics.InformationCornerRadius`
                MaxWidth=`KitchenMetrics.ChatContentMaxWidth`
                HorizontalAlignment=`Speaker == "You" ? HorizontalAlignment.Right : HorizontalAlignment.Left`>
            <StackPanel Spacing=`KitchenMetrics.InlineGap`>
                <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.ControlGap`>
                    <TextBlock Text=`Speaker`
                               Foreground=`Speaker == "You" ? theme.Accent.Value : theme.SecondaryText.Value`
                               FontSize=11 FontWeight=`FontWeights.SemiBold` />
                    <TextBlock Text=`TimeText`
                               Foreground=`theme.SecondaryText.Value` FontSize=11
                               Visibility=`Vis(TimeText.Length > 0)` />
                </StackPanel>
                <ChatMarkdownText Markdown=`Text` AutomationPrefix=`AutomationPrefix` />
                if (`IsPending`) {
                    <TextBlock Text="Sending…" Foreground=`theme.SecondaryText.Value` FontSize=11 />
                } else if (`IsStreaming`) {
                    <TextBlock Text="In progress…" Foreground=`theme.SecondaryText.Value` FontSize=11 />
                }
            </StackPanel>
        </Border>
    </root>
    """)]
public sealed partial class ChatMessageBubble : IQuickMarkupComponent<UIElement>
{
    private KitchenTheme theme = KitchenTheme.Global;

    private static Visibility Vis(bool condition) =>
        condition ? Visibility.Visible : Visibility.Collapsed;
}
