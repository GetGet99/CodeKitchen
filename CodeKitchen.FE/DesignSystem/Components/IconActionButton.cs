using CodeKitchen.FE.DesignSystem;

namespace CodeKitchen.FE.DesignSystem.Components;

[QuickMarkup("""
    using CodeKitchen.FE.DesignSystem;
    required Symbol Icon;
    required double IconSize;
    required string ToolTip;
    required string AccessibleName;
    required string AutomationId;
    <root>
        <Button Padding=`KitchenMetrics.IconActionPadding`
                ToolTipService.ToolTip=`ToolTip`
                AutomationProperties.Name=`AccessibleName`
                AutomationProperties.AutomationId=`AutomationId`
                @Click+=`await InvokeAsync()`>
            <SymbolGlyph Symbol=`Icon` FontSize=`IconSize` VerticalAlignment=Center />
        </Button>
    </root>
""")]
public sealed partial class IconActionButton : IQuickMarkupComponent<UIElement>
{
    public event Func<Task>? Invoked;

    private async Task InvokeAsync()
    {
        if (Invoked is { } invoked)
        {
            await invoked();
        }
    }
}
