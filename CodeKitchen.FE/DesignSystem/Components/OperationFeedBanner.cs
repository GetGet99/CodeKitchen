namespace CodeKitchen.FE.DesignSystem.Components;

[QuickMarkup("""
    bool IsRunning;
    string? CurrentLabel;
    string? ErrorMessage;
    string? LogTail;
    bool ShowLog;
    <root>
        <StackPanel Spacing=`KitchenMetrics.CompactGap`>
            <Border Visibility=`Vis(IsRunning)` Background=`theme.AttentionSurface.Value`
                    CornerRadius=`KitchenMetrics.InformationCornerRadius` Padding=`KitchenMetrics.CardInsets`>
                <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.ControlGap`>
                    <ProgressRing Width=`KitchenMetrics.ProgressIndicatorSize`
                                  Height=`KitchenMetrics.ProgressIndicatorSize` IsActive=true />
                    <TextBlock Text=`CurrentLabel ?? ""` VerticalAlignment=Center />
                </StackPanel>
            </Border>
            <Border Visibility=`Vis(ErrorMessage is not null)` Background=`theme.CriticalSurface.Value`
                    CornerRadius=`KitchenMetrics.InformationCornerRadius` Padding=`KitchenMetrics.CardInsets`>
                <StackPanel Spacing=`KitchenMetrics.InlineGap`>
                    <TextBlock Text=`ErrorMessage ?? ""` TextWrapping=Wrap />
                    <Button Content=`ShowLog ? "Hide log" : "Show log"` AutomationProperties.AutomationId="OperationLogToggle"
                            HorizontalAlignment=Left
                            @Click+=`await RequestToggleLogAsync()` />
                    <TextBox Visibility=`Vis(ShowLog && LogTail is not null)` Text=`LogTail ?? ""`
                             AcceptsReturn=true IsReadOnly=true MinHeight=120 />
                </StackPanel>
            </Border>
        </StackPanel>
    </root>
    """)]
public sealed partial class OperationFeedBanner : IQuickMarkupComponent<UIElement>
{
    private KitchenTheme theme = KitchenTheme.Global;

    public event Func<Task>? LogToggleRequested;

    private static Visibility Vis(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;

    private Task RequestToggleLogAsync() =>
        LogToggleRequested is { } toggle ? toggle() : Task.CompletedTask;
}
