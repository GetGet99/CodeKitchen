namespace CodeKitchen.FE.Features.Orders.Forms;

[QuickMarkup("""
    required string SelectedBaseRef;
    required `IReadOnlyList<string>` BaseRefOptions;
    <ComboBox Header="Base branch" PlaceholderText="Select base branch"
              AutomationProperties.AutomationId="StartBaseRef"
              ItemsSource=`BaseRefOptions`
              SelectedItem=`SelectedBaseRef`
              SelectedItem+=>`selected => SelectedBaseRef = selected as string ?? ""` />
    """)]
public sealed partial class StartOrderForm : IQuickMarkupComponent<UIElement>;
