using CodeKitchen.FE.DesignSystem;

namespace CodeKitchen.FE.Features.Benches.Components;

[QuickMarkup("""
    using CodeKitchen.FE.DesignSystem;
    required BenchInfo Bench;
    <root>
        <StackPanel>
            <Grid ColumnSpacing=`KitchenMetrics.ControlGap`
                  Margin=`new Thickness(0,KitchenMetrics.ControlGap,0,KitchenMetrics.ControlGap)`
                  ColumnDefinitions=<>
                <ColumnDefinition Width=Auto />
                <ColumnDefinition />
                <ColumnDefinition Width=Auto />
            </>>
                <StackPanel Spacing=`KitchenMetrics.CompactGap` VerticalAlignment=Center>
                    <TextBlock Text=`$"Bench {Bench.Number:D2}"` FontWeight=`FontWeights.SemiBold` />
                    <StatusLabel Label=`Bench.State.ToString()` Tone=`StateTone(Bench.State)`
                                 Icon=`StateIcon(Bench.State)` />
                </StackPanel>
                <StackPanel Grid.Column=1 Spacing=`KitchenMetrics.CompactGap`
                            VerticalAlignment=Center>
                    <BenchHealthLabel Health=`Bench.Health` />
                    <TextBlock Visibility=`Vis(Bench.Diagnostic is not null)`
                               Text=`Bench.Diagnostic` TextWrapping=Wrap />
                </StackPanel>
                <StackPanel Grid.Column=2 Orientation=Horizontal Spacing=`KitchenMetrics.CompactGap`
                            HorizontalAlignment=Right VerticalAlignment=Center>
                    <Button Visibility=`Vis(Bench.OrderNumber is not null)`
                            Content=`$"Order #{Bench.OrderNumber.GetValueOrDefault():D3}"`
                            AutomationProperties.AutomationId=`$"BenchOrderLink_{Bench.Number}"`
                            @Click+=`await RequestOpenOrderAsync()` />
                    <Button Padding=`KitchenMetrics.IconActionPadding`
                            ToolTipService.ToolTip="More bench actions"
                            AutomationProperties.Name="More bench actions"
                            AutomationProperties.AutomationId=`$"BenchMore_{Bench.Number}"`
                            Flyout=benchActions=<MenuFlyout Placement=BottomEdgeAlignedRight>
                        <MenuFlyoutItem Text="Recheck"
                                        Icon=<SymbolIcon Symbol=Sync />
                                        AutomationProperties.AutomationId=`$"BenchRecheck_{Bench.Number}"`
                                        @Click+=`await RequestRecheckAsync()` />
                        <MenuFlyoutSeparator />
                        <MenuFlyoutItem Text="Open in editor"
                                        Icon=<SymbolIcon Symbol=Edit />
                                        AutomationProperties.AutomationId=`$"BenchEditor_{Bench.Number}"`
                                        @Click+=`await RequestEditorAsync()` />
                        <MenuFlyoutItem Text="Open in file manager"
                                        Icon=<SymbolIcon Symbol=OpenLocal />
                                        AutomationProperties.AutomationId=`$"BenchFileManager_{Bench.Number}"`
                                        @Click+=`await RequestFileManagerAsync()` />
                        <MenuFlyoutItem Text="Open in terminal"
                                        Icon=<SymbolIcon Symbol=`Symbol.Terminal` />
                                        AutomationProperties.AutomationId=`$"BenchTerminal_{Bench.Number}"`
                                        @Click+=`await RequestTerminalAsync()` />
                        if (`Bench.State == BenchState.Available`) {
                            <MenuFlyoutSeparator />
                            <MenuFlyoutItem Text="Delete"
                                            Icon=<SymbolIcon Symbol=Delete />
                                            AutomationProperties.AutomationId=`$"BenchDelete_{Bench.Number}"`
                                            @Click+=`await RequestRemoveAsync()` />
                            <MenuFlyoutItem Text="Release ownership"
                                            Icon=<SymbolIcon Symbol=UnPin />
                                            AutomationProperties.AutomationId=`$"BenchRelease_{Bench.Number}"`
                                            @Click+=`await RequestReleaseAsync()` />
                        }
                    </MenuFlyout>>
                        <SymbolIcon Symbol=More />
                    </Button>
                </StackPanel>
            </Grid>
            <Border Height=1 Background=`theme.Divider.Value` />
        </StackPanel>
    </root>
    """)]
public sealed partial class BenchRow : IQuickMarkupComponent<UIElement>
{
    private KitchenTheme theme = KitchenTheme.Global;

    public event Func<long, Task>? OpenOrderRequested;
    public event Func<long, Task>? RecheckRequested;
    public event Func<BenchRef, WorkspaceTarget, Task>? WorkspaceRequested;
    public event Func<long, Task>? RemoveRequested;
    public event Func<long, Task>? ReleaseOwnershipRequested;

    private static Visibility Vis(bool visible) =>
        visible ? Visibility.Visible : Visibility.Collapsed;

    private static StatusTone StateTone(BenchState state) => state switch
    {
        BenchState.Occupied => StatusTone.Attention,
        BenchState.Preparing => StatusTone.Caution,
        _ => StatusTone.Neutral
    };

    private static Symbol StateIcon(BenchState state) => state switch
    {
        BenchState.Occupied => Symbol.Play,
        BenchState.Preparing => Symbol.Sync,
        BenchState.Ready => Symbol.CheckMark,
        _ => Symbol.Folder
    };

    private Task RequestOpenOrderAsync() =>
        OpenOrderRequested is { } request && Bench.OrderNumber is { } orderNumber
            ? request(orderNumber)
            : Task.CompletedTask;

    private Task RequestRecheckAsync() =>
        RecheckRequested is { } request ? request(Bench.Number) : Task.CompletedTask;

    private Task RequestWorkspaceAsync(WorkspaceTarget target) =>
        WorkspaceRequested is { } request
            ? request(new BenchRef(Bench.Number, Bench.Path, Bench.State, Bench.Health), target)
            : Task.CompletedTask;

    private Task RequestEditorAsync() => RequestWorkspaceAsync(WorkspaceTarget.Editor);

    private Task RequestFileManagerAsync() => RequestWorkspaceAsync(WorkspaceTarget.FileManager);

    private Task RequestTerminalAsync() => RequestWorkspaceAsync(WorkspaceTarget.Terminal);

    private Task RequestRemoveAsync() =>
        RemoveRequested is { } request ? request(Bench.Number) : Task.CompletedTask;

    private Task RequestReleaseAsync() =>
        ReleaseOwnershipRequested is { } request ? request(Bench.Number) : Task.CompletedTask;
}
