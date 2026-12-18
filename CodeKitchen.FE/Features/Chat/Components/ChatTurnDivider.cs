using CodeKitchen.FE.DesignSystem.Components;

namespace CodeKitchen.FE.Features.Chat.Components;

[QuickMarkup("""
    required ChatTurnStatus Status;
    required string Text;
    required string TimeText;
    <root>
        <StackPanel Margin=`new Thickness(0,KitchenMetrics.CompactGap,0,KitchenMetrics.CompactGap)`
                    Spacing=`KitchenMetrics.InlineGap`>
            <Border BorderBrush=`theme.Divider.Value`
                    BorderThickness=`new Thickness(0,1,0,0)` />
            <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.IconTextGap`
                        HorizontalAlignment=Center>
                if (`Status != ChatTurnStatus.Started`) {
                    <SymbolGlyph Symbol=`DividerSymbol(Status)` FontSize=`KitchenMetrics.CompactIconSize`
                                 Foreground=`DividerBrush(Status)` VerticalAlignment=Center />
                }
                <TextBlock Text=`Text` FontSize=11
                           Foreground=`DividerBrush(Status)`
                           IsTextSelectionEnabled=true />
                <TextBlock Text=`TimeText` FontSize=11
                           Foreground=`theme.SecondaryText.Value`
                           Visibility=`Vis(TimeText.Length > 0)` />
            </StackPanel>
        </StackPanel>
    </root>
    """)]
public sealed partial class ChatTurnDivider : IQuickMarkupComponent<UIElement>
{
    private KitchenTheme theme = KitchenTheme.Global;

    private static Visibility Vis(bool condition) =>
        condition ? Visibility.Visible : Visibility.Collapsed;

    private static Symbol DividerSymbol(ChatTurnStatus status) => status switch
    {
        ChatTurnStatus.Completed => Symbol.CheckMark,
        ChatTurnStatus.Failed => Symbol.Cancel,
        ChatTurnStatus.Cancelled => Symbol.Cancel,
        _ => Symbol.Message
    };

    private Brush DividerBrush(ChatTurnStatus status) => status switch
    {
        ChatTurnStatus.Completed => theme.Success.Value!,
        ChatTurnStatus.Failed => theme.Critical.Value!,
        ChatTurnStatus.Cancelled => theme.Caution.Value!,
        _ => theme.SecondaryText.Value!
    };

    public static string DefaultText(ChatTurnStatus status) => status switch
    {
        ChatTurnStatus.Started => "Turn started",
        ChatTurnStatus.Completed => "Turn completed",
        ChatTurnStatus.Cancelled => "Turn cancelled",
        ChatTurnStatus.Failed => "Turn failed",
        _ => "Turn updated"
    };
}
