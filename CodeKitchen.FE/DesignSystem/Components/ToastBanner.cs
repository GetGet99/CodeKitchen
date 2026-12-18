namespace CodeKitchen.FE.DesignSystem.Components;

[QuickMarkup("""
    string? Message;
    <root>
        <Border Visibility=`Vis(Message is not null)`
                Background=`theme.InformationSurface.Value`
                BorderBrush=`theme.InformationStroke.Value` BorderThickness=1
                CornerRadius=`KitchenMetrics.InformationCornerRadius` Padding=`KitchenMetrics.CardInsets`
                AutomationProperties.LiveSetting=Polite>
            <TextBlock Text=`Message ?? ""` AutomationProperties.LiveSetting=Polite
                       AutomationProperties.Name=`Message ?? ""` TextWrapping=Wrap />
        </Border>
    </root>
    """)]
public sealed partial class ToastBanner : IQuickMarkupComponent<UIElement>
{
    private KitchenTheme theme = KitchenTheme.Global;

    private static Visibility Vis(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;
}
