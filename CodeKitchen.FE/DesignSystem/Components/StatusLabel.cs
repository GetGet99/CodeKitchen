using CodeKitchen.FE.DesignSystem;

namespace CodeKitchen.FE.DesignSystem.Components;

public enum StatusTone
{
    Neutral,
    Success,
    Caution,
    Attention,
    Critical
}

[QuickMarkup("""
    using CodeKitchen.FE.DesignSystem;
    required string Label;
    required StatusTone Tone;
    required Symbol Icon;
    <root>
        <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.InlineGap`
                    AutomationProperties.Name=`Label`>
            <SymbolIcon Symbol=`Icon` Foreground=`ToneBrush(Tone)` />
            <TextBlock Text=`Label` Foreground=`ToneBrush(Tone)`
                       VerticalAlignment=Center />
        </StackPanel>
    </root>
    """)]
public sealed partial class StatusLabel : IQuickMarkupComponent<UIElement>
{
    private KitchenTheme theme = KitchenTheme.Global;

    private Brush ToneBrush(StatusTone tone) => tone switch
    {
        StatusTone.Success => theme.Success.Value!,
        StatusTone.Caution => theme.Caution.Value!,
        StatusTone.Attention => theme.Attention.Value!,
        StatusTone.Critical => theme.Critical.Value!,
        _ => theme.SecondaryText.Value!
    };

}
