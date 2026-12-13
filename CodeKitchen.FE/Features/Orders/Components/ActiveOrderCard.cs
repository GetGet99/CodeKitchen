using CodeKitchen.FE.DesignSystem;

namespace CodeKitchen.FE.Features.Orders.Components;

[QuickMarkup("""
    using CodeKitchen.FE.DesignSystem;
    required OrderCard Card;
    <root>
        <Border MinWidth=`KitchenMetrics.OrderCardMinWidth`
                MaxWidth=`KitchenMetrics.OrderCardMaxWidth`
                CornerRadius=`KitchenMetrics.InformationCornerRadius`
                Background=`theme.InformationSurface.Value`
                BorderBrush=`theme.InformationStroke.Value` BorderThickness=1
                Padding=`KitchenMetrics.CardInsets`>
            <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                <OrderCardHeader Card=`Card` />
                <StackPanel Spacing=`KitchenMetrics.CompactGap`
                            Margin=`new Thickness(0,KitchenMetrics.ControlGap,0,KitchenMetrics.ControlGap)`>
                    <TextBlock Text=`Card.Title` FontSize=`KitchenMetrics.SectionTitleSize`
                               FontWeight=`FontWeights.SemiBold` TextWrapping=Wrap
                               MaxLines=2 TextTrimming=CharacterEllipsis />
                    <TextBlock Visibility=`Vis(Card.BranchName is not null)`
                               Text=`Card.BranchName` TextTrimming=CharacterEllipsis
                               Foreground=`theme.SecondaryText.Value` />
                </StackPanel>
                <WrapPanel>
                    <IconActionButton Icon=`Symbol.View` ToolTip="View order details"
                                      AccessibleName="View order details"
                                      AutomationId=`$"CardOpen_{Card.Number}"`
                                      Invoked+=`RequestOpenAsync` />
                    if (`Card.Bench is not null`) {
                        <IconActionButton Icon=`Symbol.Code` ToolTip="Open bench in editor"
                                          AccessibleName="Open bench in editor"
                                          AutomationId=`$"CardEditor_{Card.Number}"`
                                          Invoked+=`RequestEditorAsync` />
                        <IconActionButton Icon=`Symbol.OpenLocal` ToolTip="Open bench in file manager"
                                          AccessibleName="Open bench in file manager"
                                          AutomationId=`$"CardFileManager_{Card.Number}"`
                                          Invoked+=`RequestFileManagerAsync` />
                        <IconActionButton Icon=`Symbol.Terminal` ToolTip="Open bench in terminal"
                                          AccessibleName="Open bench in terminal"
                                          AutomationId=`$"CardTerminal_{Card.Number}"`
                                          Invoked+=`RequestTerminalAsync` />
                    }
                    <SplitButton AutomationProperties.Name="Mark as served"
                                 AutomationProperties.AutomationId=`$"CardServe_{Card.Number}"`
                                 IsEnabled=`Card.Bench?.Health == BenchHealth.Ok`
                                 @Click+=`await RequestServeAsync()`
                                 Flyout=serveMenu=<MenuFlyout Placement=BottomEdgeAlignedRight>
                        <MenuFlyoutItem Text="Abandon"
                                        Icon=<SymbolIcon Symbol=Delete />
                                        AutomationProperties.AutomationId=`$"CardAbandon_{Card.Number}"`
                                        @Click+=`await RequestAbandonAsync()` />
                    </MenuFlyout>>
                        <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.InlineGap`
                                    VerticalAlignment=Center>
                            <SymbolIcon Symbol=Accept />
                            <TextBlock Text="Serve" VerticalAlignment=Center />
                        </StackPanel>
                    </SplitButton>
                </WrapPanel>
            </StackPanel>
        </Border>
    </root>
    """)]
public sealed partial class ActiveOrderCard : IQuickMarkupComponent<UIElement>
{
    private KitchenTheme theme = KitchenTheme.Global;

    public event Func<long, Task>? OpenRequested;
    public event Func<long, WorkspaceTarget, Task>? WorkspaceRequested;
    public event Func<OrderCard, Task>? ServeRequested;
    public event Func<OrderCard, Task>? AbandonRequested;

    private static Visibility Vis(bool visible) =>
        visible ? Visibility.Visible : Visibility.Collapsed;

    private Task RequestOpenAsync() =>
        OpenRequested is { } request ? request(Card.Number) : Task.CompletedTask;

    private Task RequestWorkspaceAsync(WorkspaceTarget target) =>
        WorkspaceRequested is { } request ? request(Card.Number, target) : Task.CompletedTask;

    private Task RequestEditorAsync() => RequestWorkspaceAsync(WorkspaceTarget.Editor);

    private Task RequestFileManagerAsync() => RequestWorkspaceAsync(WorkspaceTarget.FileManager);

    private Task RequestTerminalAsync() => RequestWorkspaceAsync(WorkspaceTarget.Terminal);

    private Task RequestServeAsync() =>
        ServeRequested is { } request ? request(Card) : Task.CompletedTask;

    private Task RequestAbandonAsync() =>
        AbandonRequested is { } request ? request(Card) : Task.CompletedTask;
}
