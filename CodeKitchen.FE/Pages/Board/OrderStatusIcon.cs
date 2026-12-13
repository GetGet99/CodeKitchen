using CodeKitchen.Contracts.Orders;

namespace CodeKitchen.FE.Pages.Board;

[QuickMarkup("""
    <root>
        <StackPanel Orientation=Horizontal Spacing=2>
            <TextBlock Text=`StatusIcon(_status)` FontSize=16 />
        </StackPanel>
    </root>
    """)]
public sealed partial class OrderStatusIcon : IQuickMarkupComponent<UIElement>
{
    private OrderStatus _status = OrderStatus.Planned;

    private static string StatusIcon(OrderStatus status) => status switch
    {
        OrderStatus.Planned => "○",
        OrderStatus.Active => "●",
        OrderStatus.Served => "✓",
        OrderStatus.Abandoned => "✕",
        _ => "?"
    };

    [QuickMarkupConstructor]
    private void Ctor(OrderStatus status)
    {
        _status = status;
        Init(status);
    }
}
