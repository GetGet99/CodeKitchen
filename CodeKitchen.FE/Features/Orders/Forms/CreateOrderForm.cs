namespace CodeKitchen.FE.Features.Orders.Forms;

[QuickMarkup("""
    required string Title;
    required bool CreateWithBench;
    string? ValidationMessage;
    <root>
        <StackPanel Spacing=`KitchenMetrics.ControlGap`>
            <TextBox Header="Title" PlaceholderText="What needs cooking?"
                     AutomationProperties.AutomationId="CreateTitle"
                     Text<=>`Title` />
            <CheckBox Content="Give this order a bench now"
                      AutomationProperties.AutomationId="CreateWithBench"
                      IsChecked=`CreateWithBench`
                      IsChecked+=>`isChecked => CreateWithBench = isChecked == true` />
            <InlineError Message=`ValidationMessage ?? ""`
                         Visibility=`Vis(ValidationMessage is not null)` />
        </StackPanel>
    </root>
    """)]
public sealed partial class CreateOrderForm : IQuickMarkupComponent<UIElement>
{
    private static Visibility Vis(bool visible) =>
        visible ? Visibility.Visible : Visibility.Collapsed;
}
