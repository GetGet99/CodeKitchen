namespace CodeKitchen.FE.Features.Benches.Forms;

[QuickMarkup("""
    using CodeKitchen.FE.State;
    required BenchRemovalPrompt Prompt;
    <root>
        <StackPanel Spacing=`KitchenMetrics.ControlGap`>
            <TextBlock Text=`Prompt.Message` TextWrapping=Wrap />
            <TextBlock Text=`Prompt.Path` TextWrapping=Wrap IsTextSelectionEnabled=true
                       AutomationProperties.AutomationId=`$"BenchRemovalPath_{Prompt.BenchNumber}"` />
            <TextBlock Text=`Prompt.Command` TextWrapping=Wrap IsTextSelectionEnabled=true
                       Foreground=`theme.SecondaryText.Value` />
            <InlineError Message=`Prompt.Risk` Visibility=`Vis(Prompt.Risk.Length > 0)` />
        </StackPanel>
    </root>
    """)]
public sealed partial class BenchRemovalForm : IQuickMarkupComponent<UIElement>
{
    private KitchenTheme theme = KitchenTheme.Global;

    private static Visibility Vis(bool visible) =>
        visible ? Visibility.Visible : Visibility.Collapsed;
}
