using CodeKitchen.FE.DesignSystem;

namespace CodeKitchen.FE.Features.Orders.Components;

[QuickMarkup("""
    using CodeKitchen.FE.DesignSystem;
    required OrderCard Card;
    required bool CanStart;
    <root>
        <Border MinWidth=`KitchenMetrics.OrderCardMinWidth`
                MaxWidth=`KitchenMetrics.OrderCardMaxWidth`
                Margin=`new Thickness(0,0,KitchenMetrics.OrderCardGap,KitchenMetrics.OrderCardGap)`
                CornerRadius=`KitchenMetrics.InformationCornerRadius`
                Background=`theme.InformationSurface.Value`
                BorderBrush=`theme.InformationStroke.Value` BorderThickness=1
                Padding=`KitchenMetrics.CardInsets`>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <OrderCardHeader Card=`Card` />
                <TextBlock Text=`Card.Title` FontSize=`KitchenMetrics.SectionTitleSize`
                           FontWeight=`FontWeights.SemiBold` TextWrapping=Wrap
                           MaxLines=2 TextTrimming=CharacterEllipsis
                           Margin=`new Thickness(0,KitchenMetrics.ControlGap,0,KitchenMetrics.ControlGap)` />
                <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.CompactGap`>
                    <IconActionButton Icon=`Symbol.View` IconSize=`KitchenMetrics.CompactIconSize`
                                      ToolTip="View order details"
                                      AccessibleName="View order details"
                                      AutomationId=`$"CardOpen_{Card.Number}"`
                                      Invoked+=`RequestOpenAsync` />
                    <SplitButton AutomationProperties.Name="Start order"
                                  AutomationProperties.AutomationId=`$"CardStart_{Card.Number}"`
                                  IsEnabled=`CanStart`
                                  ToolTipService.ToolTip=`CanStart ? "Start order" : "No bench available. Serve or abandon an order, or remove an unused bench."`
                                  @Click+=`await RequestStartAsync()`
                                  Flyout=startMenu=<MenuFlyout Placement=BottomEdgeAlignedRight>
                        <MenuFlyoutItem Text="Start from different base branch"
                                        Icon=<SymbolIcon Symbol=Play />
                                        AutomationProperties.AutomationId=`$"CardStartBase_{Card.Number}"`
                                        @Click+=`await RequestStartWithBaseAsync()` />
                        if (`CanStart`) {
                            <MenuFlyoutSeparator />
                            <MenuFlyoutItem Text="Abandon"
                                            Icon=<SymbolIcon Symbol=Delete />
                                            AutomationProperties.AutomationId=`$"CardAbandonPlanned_{Card.Number}"`
                                            @Click+=`await RequestAbandonAsync()` />
                        }
                    </MenuFlyout>>
                        <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.IconTextGap`
                                    VerticalAlignment=Center>
                            <SymbolGlyph Symbol=Play FontSize=`KitchenMetrics.CompactIconSize`
                                         VerticalAlignment=Center />
                            <TextBlock Text="Start" VerticalAlignment=Center />
                        </StackPanel>
                    </SplitButton>
                    if (`!CanStart`) {
                        <Button Padding=`KitchenMetrics.IconActionPadding`
                                ToolTipService.ToolTip="More order actions"
                                AutomationProperties.Name="More order actions"
                                AutomationProperties.AutomationId=`$"CardMore_{Card.Number}"`
                                Flyout=moreActions=<MenuFlyout Placement=BottomEdgeAlignedRight>
                            <MenuFlyoutItem Text="Abandon"
                                            Icon=<SymbolIcon Symbol=Delete />
                                            AutomationProperties.AutomationId=`$"CardAbandonPlanned_{Card.Number}"`
                                            @Click+=`await RequestAbandonAsync()` />
                        </MenuFlyout>>
                            <SymbolGlyph Symbol=More FontSize=`KitchenMetrics.CompactIconSize`
                                         VerticalAlignment=Center />
                        </Button>
                    }
                </StackPanel>
            </StackPanel>
        </Border>
    </root>
    """)]
public sealed partial class PlannedOrderCard : IQuickMarkupComponent<UIElement>
{
    private KitchenTheme theme = KitchenTheme.Global;

    public event Func<long, Task>? OpenRequested;
    public event Func<long, Task>? StartRequested;
    public event Func<long, Task>? StartWithBaseRequested;
    public event Func<long, Task>? AbandonRequested;

    private Task RequestOpenAsync() =>
        OpenRequested is { } request ? request(Card.Number) : Task.CompletedTask;

    private Task RequestStartAsync() =>
        StartRequested is { } request ? request(Card.Number) : Task.CompletedTask;

    private Task RequestStartWithBaseAsync() =>
        StartWithBaseRequested is { } request ? request(Card.Number) : Task.CompletedTask;

    private Task RequestAbandonAsync() =>
        AbandonRequested is { } request ? request(Card.Number) : Task.CompletedTask;
}
