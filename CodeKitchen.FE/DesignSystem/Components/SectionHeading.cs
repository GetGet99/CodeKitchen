using CodeKitchen.FE.DesignSystem;

namespace CodeKitchen.FE.DesignSystem.Components;

[QuickMarkup("""
    using CodeKitchen.FE.DesignSystem;
    required string Title;
    <root>
        <TextBlock Text=`Title` FontSize=`KitchenMetrics.SectionTitleSize`
                   FontWeight=`FontWeights.SemiBold` />
    </root>
""")]
public sealed partial class SectionHeading : IQuickMarkupComponent<UIElement>;
