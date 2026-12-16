using CodeKitchen.FE.DesignSystem;

namespace CodeKitchen.FE.Features.Orders.Components;

[QuickMarkup("""
    using CodeKitchen.FE.DesignSystem;
    required OrderCard Card;
    required OrderChatStatus ChatStatus;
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
                <OrderChatStatusLabel Status=`ChatStatus` />
                <InlineError Message=`Card.Diagnostic ?? ""`
                             Visibility=`Vis(Card.Diagnostic is not null)` />
                <StackPanel Spacing=`KitchenMetrics.CompactGap`
                            Margin=`new Thickness(0,KitchenMetrics.ControlGap,0,KitchenMetrics.ControlGap)`>
                    <TextBlock Text=`Card.Title` FontSize=`KitchenMetrics.SectionTitleSize`
                               FontWeight=`FontWeights.SemiBold` TextWrapping=Wrap
                               MaxLines=2 TextTrimming=CharacterEllipsis />
                    <TextBlock Visibility=`Vis(Card.BranchName is not null)`
                               Text=`Card.BranchName` TextTrimming=CharacterEllipsis
                               Foreground=`theme.SecondaryText.Value` />
                </StackPanel>
                <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.CompactGap`>
                    <IconActionButton Icon=`Symbol.View` IconSize=`KitchenMetrics.CompactIconSize`
                                      ToolTip="View order details"
                                      AccessibleName="View order details"
                                      AutomationId=`$"CardOpen_{Card.Number}"`
                                      Invoked+=`RequestOpenAsync` />
                    <Button Visibility=`Vis(Card.Bench is not null)`
                            Padding=`KitchenMetrics.IconActionPadding`
                            ToolTipService.ToolTip="Open bench in editor, file manager, or terminal"
                            AutomationProperties.Name="Open bench actions"
                            AutomationProperties.AutomationId=`$"CardWorkspace_{Card.Number}"`
                            Flyout=workspaceActions=<MenuFlyout Placement=BottomEdgeAlignedRight>
                        <MenuFlyoutItem Text="Open in editor"
                                        Icon=<SymbolIcon Symbol=Edit />
                                        AutomationProperties.AutomationId=`$"CardEditor_{Card.Number}"`
                                        @Click+=`await RequestEditorAsync()` />
                        <MenuFlyoutItem Text="Open in file manager"
                                        Icon=<SymbolIcon Symbol=OpenLocal />
                                        AutomationProperties.AutomationId=`$"CardFileManager_{Card.Number}"`
                                        @Click+=`await RequestFileManagerAsync()` />
                        <MenuFlyoutItem Text="Open in terminal"
                                        Icon=<SymbolIcon Symbol=`Symbol.Terminal` />
                                        AutomationProperties.AutomationId=`$"CardTerminal_{Card.Number}"`
                                        @Click+=`await RequestTerminalAsync()` />
                    </MenuFlyout>>
                        <SymbolGlyph Symbol=Folder FontSize=`KitchenMetrics.CompactIconSize`
                                     VerticalAlignment=Center />
                    </Button>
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
                        <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.IconTextGap`
                                    VerticalAlignment=Center>
                            <SymbolGlyph Symbol=Accept FontSize=`KitchenMetrics.CompactIconSize`
                                         VerticalAlignment=Center />
                            <TextBlock Text="Serve" VerticalAlignment=Center />
                        </StackPanel>
                    </SplitButton>
                </StackPanel>
            </StackPanel>
        </Border>
    </root>
    """)]
public sealed partial class ActiveOrderCard : IQuickMarkupComponent<UIElement>
{
    private KitchenTheme theme = KitchenTheme.Global;

    public event Func<long, Task>? OpenRequested;
    public event Func<BenchRef, WorkspaceTarget, Task>? WorkspaceRequested;
    public event Func<OrderCard, Task>? ServeRequested;
    public event Func<OrderCard, Task>? AbandonRequested;

    private static Visibility Vis(bool visible) =>
        visible ? Visibility.Visible : Visibility.Collapsed;

    private Task RequestOpenAsync() =>
        OpenRequested is { } request ? request(Card.Number) : Task.CompletedTask;

    private Task RequestWorkspaceAsync(WorkspaceTarget target) =>
        Card.Bench is { } bench && WorkspaceRequested is { } request
            ? request(bench, target)
            : Task.CompletedTask;

    private Task RequestEditorAsync() => RequestWorkspaceAsync(WorkspaceTarget.Editor);

    private Task RequestFileManagerAsync() => RequestWorkspaceAsync(WorkspaceTarget.FileManager);

    private Task RequestTerminalAsync() => RequestWorkspaceAsync(WorkspaceTarget.Terminal);

    private Task RequestServeAsync() =>
        ServeRequested is { } request ? request(Card) : Task.CompletedTask;

    private Task RequestAbandonAsync() =>
        AbandonRequested is { } request ? request(Card) : Task.CompletedTask;
}
