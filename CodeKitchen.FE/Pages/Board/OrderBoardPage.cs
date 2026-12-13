using CodeKitchen.FE;
using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Pages.Board;

[QuickMarkup("""
    <root>
        <Grid @Loaded+=`await LoadOnceAsync()`>
            <StackPanel Spacing=8>
                <TextBlock Text="Order Board" FontSize=28 FontWeight=`FontWeights.SemiBold` />
                <TextBlock Visibility=`Vis(ErrorMessage is not null)` Text=`ErrorMessage` Foreground=`errorBrush`
                           MaxWidth=400 TextWrapping=Wrap HorizontalAlignment=Left />
                <ProgressRing Visibility=`Vis(IsLoading && Active.Count == 0 && Planned.Count == 0)` IsActive=true />
                if (`Active.Count > 0`) {
                    <StackPanel Spacing=8 Margin=`new Thickness(0,16,0,0)`>
                        <TextBlock Text="Active" FontWeight=`FontWeights.SemiBold` />
                        <WrapPanel>
                            foreach (var card in `Active`) {
                                <Border Width=400 Height=220 HorizontalAlignment=Left CornerRadius=8 Background=`cardBackground` BorderBrush=`cardStroke` BorderThickness=1 Padding=16 Margin=`new Thickness(0,0,12,12)`>
                                    <Grid RowDefinitions=<>
                                        <RowDefinition Height=Auto />
                                        <RowDefinition />
                                        <RowDefinition Height=Auto />
                                    </>>
                                    <StackPanel Grid.Row=0 Orientation=Horizontal Spacing=8>
                                        <TextBlock Text=`$"#{card.Number:D3}"` FontWeight=`FontWeights.SemiBold` />
                                        <OrderStatusIcon(`card.Status`) />
                                        <TextBlock Text=`card.Status.ToString()` Opacity=0.7 />
                                        <TextBlock Visibility=`Vis(card.Bench is not null)` Text=`$"Bench {card.Bench?.Number:D2}"` Opacity=0.7 />
                                    </StackPanel>
                                    <StackPanel Grid.Row=1 Spacing=4 VerticalAlignment=Top>
                                        <TextBlock Text=`card.Title` FontSize=18 FontWeight=`FontWeights.SemiBold`
                                                   TextWrapping=Wrap MaxLines=2 TextTrimming=CharacterEllipsis />
                                        <TextBlock Visibility=`Vis(card.BranchName is not null)` Text=`card.BranchName`
                                                   Opacity=0.6 MaxLines=1 TextTrimming=CharacterEllipsis />
                                    </StackPanel>
                                    <Grid Grid.Row=2 ColumnDefinitions=<>
                                        <ColumnDefinition />
                                        <ColumnDefinition Width=Auto />
                                    </> ColumnSpacing=16>
                                        <StackPanel Orientation=Horizontal Spacing=4 VerticalAlignment=Center>
                                            <Button Padding=`new Thickness(6,4,6,4)` ToolTipService.ToolTip="View order details"
                                                    AutomationProperties.Name="View order details"
                                                    AutomationProperties.AutomationId=`$"CardOpen_{card.Number}"`
                                                    @Click+=`OpenOrder(card)`>
                                                <FontIcon Glyph=`((char)Symbol.View).ToString()` FontSize=11 />
                                            </Button>
                                            if (`card.Bench is not null`) {
                                                <Button Padding=`new Thickness(6,4,6,4)` ToolTipService.ToolTip="Open bench in editor"
                                                        AutomationProperties.Name="Open bench in editor"
                                                        AutomationProperties.AutomationId=`$"CardEditor_{card.Number}"`
                                                        @Click+=`await OpenBenchAsync(card.Bench!.Number, WorkspaceTarget.Editor)`>
                                                    <FontIcon Glyph=`((char)Symbol.Code).ToString()` FontSize=11 />
                                                </Button>
                                                <Button Padding=`new Thickness(6,4,6,4)` ToolTipService.ToolTip="Open bench in file manager"
                                                        AutomationProperties.Name="Open bench in file manager"
                                                        AutomationProperties.AutomationId=`$"CardFileManager_{card.Number}"`
                                                        @Click+=`await OpenBenchAsync(card.Bench!.Number, WorkspaceTarget.FileManager)`>
                                                    <FontIcon Glyph=`((char)Symbol.OpenLocal).ToString()` FontSize=11 />
                                                </Button>
                                                <Button Padding=`new Thickness(6,4,6,4)` ToolTipService.ToolTip="Open bench in terminal"
                                                        AutomationProperties.Name="Open bench in terminal"
                                                        AutomationProperties.AutomationId=`$"CardTerminal_{card.Number}"`
                                                        @Click+=`await OpenBenchAsync(card.Bench!.Number, WorkspaceTarget.Terminal)`>
                                                    <FontIcon Glyph=`((char)Symbol.Terminal).ToString()` FontSize=11 />
                                                </Button>
                                            }
                                        </StackPanel>
                                        <SplitButton Grid.Column=1 Padding=`new Thickness(6,4,6,4)` ToolTipService.ToolTip="Mark as served"
                                                     AutomationProperties.Name="Mark as served"
                                                     AutomationProperties.AutomationId=`$"CardServe_{card.Number}"`
                                                     IsEnabled=`card.Bench?.Health == BenchHealth.Ok`
                                                     @Click+=`await ServeConfirmed(card)`
                                                     Flyout=serveMenu=<MenuFlyout Placement=BottomEdgeAlignedRight>
                                            <MenuFlyoutItem Text="Abandon"
                                                            Icon=<SymbolIcon Symbol=Delete />
                                                            AutomationProperties.AutomationId=`$"CardAbandon_{card.Number}"`
                                                            @Click+=`await RequestAbandonAsync(card)` />
                                        </MenuFlyout>>
                                            <FontIcon Glyph=`((char)Symbol.CheckMark).ToString()` FontSize=11 />
                                        </SplitButton>
                                    </Grid>
                                    </Grid>
                                </Border>
                            }
                        </WrapPanel>
                    </StackPanel>
                }
                if (`Planned.Count > 0`) {
                    <StackPanel Spacing=8 Margin=`new Thickness(0,16,0,0)`>
                        <TextBlock Text="Planned" FontWeight=`FontWeights.SemiBold` />
                        <WrapPanel>
                            foreach (var card in `Planned`) {
                                <Border Width=400 Height=220 HorizontalAlignment=Left CornerRadius=8 Background=`cardBackground` BorderBrush=`cardStroke` BorderThickness=1 Padding=16 Margin=`new Thickness(0,0,12,12)`>
                                    <Grid RowDefinitions=<>
                                        <RowDefinition Height=Auto />
                                        <RowDefinition />
                                        <RowDefinition Height=Auto />
                                    </>>
                                    <StackPanel Grid.Row=0 Orientation=Horizontal Spacing=8>
                                        <TextBlock Text=`$"#{card.Number:D3}"` FontWeight=`FontWeights.SemiBold` />
                                        <OrderStatusIcon(`card.Status`) />
                                        <TextBlock Text=`card.Status.ToString()` Opacity=0.7 />
                                    </StackPanel>
                                    <TextBlock Grid.Row=1 Text=`card.Title` FontSize=18 FontWeight=`FontWeights.SemiBold`
                                               TextWrapping=Wrap MaxLines=2 TextTrimming=CharacterEllipsis VerticalAlignment=Top />
                                    <Grid Grid.Row=2 ColumnDefinitions=<>
                                        <ColumnDefinition />
                                        <ColumnDefinition Width=Auto />
                                    </>>
                                        <Button Padding=`new Thickness(6,4,6,4)` ToolTipService.ToolTip="View order details"
                                                AutomationProperties.Name="View order details"
                                                AutomationProperties.AutomationId=`$"CardOpen_{card.Number}"`
                                                HorizontalAlignment=Left
                                                @Click+=`OpenOrder(card)`>
                                            <FontIcon Glyph=`((char)Symbol.View).ToString()` FontSize=11 />
                                        </Button>
                                        <SplitButton Grid.Column=1 AutomationProperties.Name="Start"
                                                     AutomationProperties.AutomationId=`$"CardStart_{card.Number}"`
                                                     @Click+=`await StartDefaultBaseAsync(card.Number)`
                                                     Flyout=startMenu=<MenuFlyout Placement=BottomEdgeAlignedRight>
                                            <MenuFlyoutItem Text="Start from different base branch"
                                                            AutomationProperties.AutomationId=`$"CardStartBase_{card.Number}"`
                                                            @Click+=`await StartOrderAsync(card.Number)` />
                                            <MenuFlyoutItem Text="Abandon"
                                                            Icon=<SymbolIcon Symbol=Delete />
                                                            AutomationProperties.AutomationId=`$"CardAbandonPlanned_{card.Number}"`
                                                            @Click+=`await AbandonPlannedConfirmed(card)` />
                                        </MenuFlyout>>
                                            <StackPanel Orientation=Horizontal Spacing=8>
                                                <SymbolIcon Symbol=Play VerticalAlignment=Center />
                                                <TextBlock Text="Start" VerticalAlignment=Center />
                                            </StackPanel>
                                        </SplitButton>
                                    </Grid>
                                    </Grid>
                                </Border>
                            }
                        </WrapPanel>
                    </StackPanel>
                }
                if (`Active.Count == 0 && Planned.Count == 0 && !IsLoading`) {
                    <EmptyState(`"No orders yet"`) />
                }
                <Button Content="New order" AutomationProperties.AutomationId="NewOrder"
                        HorizontalAlignment=Left Margin=`new Thickness(0,16,0,0)`
                        @Click+=`await CreateOrderAsync()` />
                <TextBlock Visibility=`Vis(ActionError is not null)` Text=`ActionError` Foreground=`errorBrush`
                           MaxWidth=400 TextWrapping=Wrap HorizontalAlignment=Left />
            </StackPanel>
        </Grid>
    </root>
    """)]
public sealed partial class OrderBoardPage : IQuickMarkupComponent<UIElement>
{
    private OrderBoardState board = null!;
    private WindowDialogService dialogs = null!;
    private bool _hasLoaded;

    private Brush errorBrush => (Brush)global::Microsoft.UI.Xaml.Application.Current.Resources["SystemFillColorCriticalBrush"];
    private Brush cardBackground => (Brush)global::Microsoft.UI.Xaml.Application.Current.Resources["CardBackgroundFillColorDefaultBrush"];
    private Brush cardStroke => (Brush)global::Microsoft.UI.Xaml.Application.Current.Resources["CardStrokeColorDefaultBrush"];

    private bool IsLoading => board.IsLoading;
    private string? ErrorMessage => board.ErrorMessage;
    private string? ActionError => board.ActionError;
    private IReadOnlyList<OrderCard> Active => board.Active;
    private IReadOnlyList<OrderCard> Planned => board.Planned;

    private static Visibility Vis(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;

    [QuickMarkupConstructor]
    private void Ctor(OrderBoardState boardState, WindowDialogService windowDialogs)
    {
        board = boardState;
        dialogs = windowDialogs;
        Init(boardState, windowDialogs);
    }

    private async Task LoadAsync()
    {
        await board.LoadAsync(CancellationToken.None);
    }

    private async Task LoadOnceAsync()
    {
        if (_hasLoaded)
        {
            return;
        }

        _hasLoaded = true;
        await LoadAsync();
    }

    private async Task CreateOrderAsync()
    {
        board.OpenCreateDialog();
        var dialog = new ContentDialog
        {
            Title = "New order",
            Content = new CreateOrderDialogContent(board).MarkupNode,
            PrimaryButtonText = "Create",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary
        };
        dialog.PrimaryButtonClick += (_, args) => args.Cancel = !board.ValidateCreate();
        if (await dialogs.ShowAsync(dialog) != ContentDialogResult.Primary)
        {
            return;
        }

        await board.CreateAsync();
    }

    private async Task StartOrderAsync(long number)
    {
        await board.OpenStartDialogAsync(number);
        var dialog = new ContentDialog
        {
            Title = $"Start order #{board.StartingOrderNumber:D3}",
            Content = new StartOrderDialogContent(board).MarkupNode,
            PrimaryButtonText = "Start",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary
        };
        if (await dialogs.ShowAsync(dialog) == ContentDialogResult.Primary)
        {
            await board.StartAsync(new StartOrderRequest(board.StartingOrderNumber, board.StartBaseRef));
        }
    }

    private void OpenOrder(OrderCard card) => board.OpenOrderCard(card);

    private async Task StartDefaultBaseAsync(long number)
    {
        await board.StartAsync(new StartOrderRequest(number, null));
    }

    private async Task OpenBenchAsync(long number, WorkspaceTarget target)
    {
        await board.OpenBenchAsync(number, target);
    }

    private async Task ServeConfirmed(OrderCard card)
    {
        await board.FinishAsync(card.Number, FinishDisposition.Served);
    }

    private async Task RequestAbandonAsync(OrderCard card)
    {
        if (card.Bench?.Health == BenchHealth.Ok)
        {
            await board.FinishAsync(card.Number, FinishDisposition.Abandoned);
            return;
        }

        var dialog = new ContentDialog
        {
            Title = $"Discard changes and abandon order #{card.Number:D3}?",
            Content = new TextBlock
            {
                Text = "This resets the bench working tree and abandons the order. Ignored files are preserved.",
                TextWrapping = TextWrapping.Wrap
            },
            PrimaryButtonText = "Discard and abandon",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close
        };
        if (await dialogs.ShowAsync(dialog) == ContentDialogResult.Primary)
        {
            await board.AbandonAndDiscardAsync(card.Number);
        }
    }

    private async Task AbandonPlannedConfirmed(OrderCard card)
    {
        await board.FinishAsync(card.Number, FinishDisposition.Abandoned);
    }
}
