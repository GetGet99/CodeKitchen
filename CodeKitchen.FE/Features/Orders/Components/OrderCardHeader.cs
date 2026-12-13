namespace CodeKitchen.FE.Features.Orders.Components;

[QuickMarkup("""
    required OrderCard Card;
    <root>
        <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.ControlGap`
                    VerticalAlignment=Center>
            <TextBlock Text=`$"#{Card.Number:D3}"` FontWeight=`FontWeights.SemiBold` />
            <OrderStatusLabel Status=`Card.Status` />
            <TextBlock Visibility=`Vis(Card.Bench is not null)`
                       Text=`$"Bench {Card.Bench?.Number:D2}"` Foreground=`theme.SecondaryText.Value` />
        </StackPanel>
    </root>
    """)]
public sealed partial class OrderCardHeader : IQuickMarkupComponent<UIElement>
{
    private KitchenTheme theme = KitchenTheme.Global;

    private static Visibility Vis(bool visible) =>
        visible ? Visibility.Visible : Visibility.Collapsed;
}
