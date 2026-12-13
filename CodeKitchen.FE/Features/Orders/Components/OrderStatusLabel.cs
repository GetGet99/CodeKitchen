namespace CodeKitchen.FE.Features.Orders.Components;

[QuickMarkup("""
    using CodeKitchen.FE.DesignSystem.Components;
    required OrderStatus Status;
    <root>
        <StatusLabel Label=`StatusText(Status)` Tone=`StatusToneFor(Status)`
                     Icon=`StatusIconFor(Status)` />
    </root>
    """)]
public sealed partial class OrderStatusLabel : IQuickMarkupComponent<UIElement>
{
    private static string StatusText(OrderStatus status) => status switch
    {
        OrderStatus.Planned => "Planned",
        OrderStatus.Active => "Active",
        OrderStatus.Paused => "Paused",
        OrderStatus.Served => "Served",
        OrderStatus.Abandoned => "Abandoned",
        _ => "Unknown"
    };

    private static StatusTone StatusToneFor(OrderStatus status) => status switch
    {
        OrderStatus.Active => StatusTone.Attention,
        OrderStatus.Served => StatusTone.Success,
        OrderStatus.Abandoned => StatusTone.Critical,
        _ => StatusTone.Neutral
    };

    private static Symbol StatusIconFor(OrderStatus status) => status switch
    {
        OrderStatus.Planned => Symbol.Clock,
        OrderStatus.Active => Symbol.Play,
        OrderStatus.Served => Symbol.CheckMark,
        OrderStatus.Abandoned => Symbol.Cancel,
        _ => Symbol.Help
    };
}
