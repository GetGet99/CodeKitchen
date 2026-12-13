using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Pages.Board;

[QuickMarkup("""
    <root>
        <Grid @Loaded+=`await LoadOnceAsync()`>
            <StackPanel Spacing=8>
                <TextBlock Text="Order Board" FontSize=28 FontWeight=`FontWeights.SemiBold` />
                <TextBlock Visibility=`Vis(ErrorMessage is not null)` Text=`ErrorMessage` Foreground=`errorBrush` />
                <ProgressRing Visibility=`Vis(IsLoading && Active.Count == 0 && Planned.Count == 0)` IsActive=true />
                <TextBlock Text="Active" FontWeight=`FontWeights.SemiBold` Margin=`new Thickness(0,16,0,0)` />
                <EmptyState(`"No active orders"`) Visibility=`Vis(Active.Count == 0)` />
                <StackPanel>
                    foreach (var card in `Active`) {
                        <Border CornerRadius=8 BorderBrush=`divider` BorderThickness=1 Padding=16 Margin=`new Thickness(0,0,0,12)`>
                            <StackPanel Spacing=8>
                                <StackPanel Orientation=Horizontal Spacing=8>
                                    <TextBlock Text=`$"#{card.Number:D3}"` FontWeight=`FontWeights.SemiBold` />
                                    <OrderStatusIcon(`card.Status`) />
                                    <TextBlock Text=`card.Status.ToString()` Opacity=0.7 />
                                    <TextBlock Visibility=`Vis(card.Bench is not null)` Text=`$"Bench {card.Bench?.Number:D2}"` Opacity=0.7 />
                                </StackPanel>
                                <TextBlock Text=`card.Title` FontSize=18 FontWeight=`FontWeights.SemiBold` TextWrapping=Wrap />
                                <TextBlock Visibility=`Vis(card.BranchName is not null)` Text=`card.BranchName` Opacity=0.6 />
                                <StackPanel Orientation=Horizontal Spacing=8>
                                    <Button Content="Mark as served" AutomationProperties.AutomationId=`$"CardServe_{card.Number}"`
                                            IsEnabled=`card.Bench?.Health == BenchHealth.Ok`
                                            @Click+=`await ServeConfirmed(card)` />
                                    <Button Content="Abandon" AutomationProperties.AutomationId=`$"CardAbandon_{card.Number}"`
                                            @Click+=`await RequestAbandonAsync(card)` />
                                    <Button Content="Open" AutomationProperties.AutomationId=`$"CardOpen_{card.Number}"`
                                            @Click+=`OpenOrder(card)` />
                                </StackPanel>
                            </StackPanel>
                        </Border>
                    }
                </StackPanel>
                <TextBlock Text="Planned" FontWeight=`FontWeights.SemiBold` Margin=`new Thickness(0,24,0,0)` />
                <EmptyState(`"No planned orders"`) Visibility=`Vis(Planned.Count == 0)` />
                <StackPanel>
                    foreach (var card in `Planned`) {
                        <Border CornerRadius=8 BorderBrush=`divider` BorderThickness=1 Padding=16 Margin=`new Thickness(0,0,0,12)`>
                            <StackPanel Spacing=8>
                                <StackPanel Orientation=Horizontal Spacing=8>
                                    <TextBlock Text=`$"#{card.Number:D3}"` FontWeight=`FontWeights.SemiBold` />
                                    <OrderStatusIcon(`card.Status`) />
                                    <TextBlock Text=`card.Status.ToString()` Opacity=0.7 />
                                </StackPanel>
                                <TextBlock Text=`card.Title` FontSize=18 FontWeight=`FontWeights.SemiBold` TextWrapping=Wrap />
                                <StackPanel Orientation=Horizontal Spacing=8>
                                    <Button Content="Start" AutomationProperties.AutomationId=`$"CardStart_{card.Number}"`
                                            @Click+=`await OpenStartDialog(card.Number)` />
                                    <Button Content="Abandon" AutomationProperties.AutomationId=`$"CardAbandonPlanned_{card.Number}"`
                                            @Click+=`await AbandonPlannedConfirmed(card)` />
                                    <Button Content="Open" AutomationProperties.AutomationId=`$"CardOpen_{card.Number}"`
                                            @Click+=`OpenOrder(card)` />
                                </StackPanel>
                            </StackPanel>
                        </Border>
                    }
                </StackPanel>
                <Button Content="New order" AutomationProperties.AutomationId="NewOrder"
                        HorizontalAlignment=Left Margin=`new Thickness(0,16,0,0)`
                        @Click+=`OpenCreateDialog()` />
                <TextBlock Visibility=`Vis(ActionError is not null)` Text=`ActionError` Foreground=`errorBrush` />
            </StackPanel>

            <Border Visibility=`Vis(ShowCreateDialog)` HorizontalAlignment=Stretch VerticalAlignment=Stretch Background=`dimBrush`>
                <Border HorizontalAlignment=Center VerticalAlignment=Center Background=`dialogBrush` CornerRadius=8 Padding=24 MinWidth=420>
                    <StackPanel Spacing=12>
                        <TextBlock Text="New order" FontSize=20 FontWeight=`FontWeights.SemiBold` />
                        <TextBox Header="Title" PlaceholderText="What needs cooking?"
                                 AutomationProperties.AutomationId="CreateTitle"
                                 Text<=>`NewOrderTitle` />
                        <CheckBox Content="Give this order a bench now" IsChecked<=>`CreateWithBench` />
                        <TextBlock Visibility=`Vis(CreateError is not null)` Text=`CreateError` Foreground=`errorBrush` />
                        <StackPanel Orientation=Horizontal Spacing=8 HorizontalAlignment=Right>
                            <Button Content="Cancel" AutomationProperties.AutomationId="CreateCancel"
                                    @Click+=`CloseCreateDialog()` />
                            <Button Content="Create" AutomationProperties.AutomationId="CreateConfirm"
                                    IsEnabled=`!IsCreating`
                                    @Click+=`await CreateOrderAsync()` />
                        </StackPanel>
                    </StackPanel>
                </Border>
            </Border>

            <Border Visibility=`Vis(ShowStartDialog)` HorizontalAlignment=Stretch VerticalAlignment=Stretch Background=`dimBrush`>
                <Border HorizontalAlignment=Center VerticalAlignment=Center Background=`dialogBrush` CornerRadius=8 Padding=24 MinWidth=460>
                    <StackPanel Spacing=12>
                        <TextBlock Text=`$"Start order #{StartingOrderNumber:D3}"` FontSize=20 FontWeight=`FontWeights.SemiBold` />
                        <ComboBox Header="Base branch" PlaceholderText="Select base branch"
                                  AutomationProperties.AutomationId="StartBaseRef"
                                  ItemsSource=`BaseRefOptions`
                                  SelectionChanged+=`OnStartRefChanged` />
                        <TextBlock Visibility=`Vis(StartError is not null)` Text=`StartError` Foreground=`errorBrush` />
                        <StackPanel Orientation=Horizontal Spacing=8 HorizontalAlignment=Right>
                            <Button Content="Cancel" AutomationProperties.AutomationId="StartCancel"
                                    @Click+=`CloseStartDialog()` />
                            <Button Content="Start" AutomationProperties.AutomationId="StartConfirm"
                                    IsEnabled=`!IsStarting`
                                    @Click+=`await StartAsync()` />
                        </StackPanel>
                    </StackPanel>
                </Border>
            </Border>
            <Border Visibility=`Vis(ConfirmDiscardOrderNumber is not null)` HorizontalAlignment=Stretch VerticalAlignment=Stretch Background=`dimBrush`>
                <ConfirmDialog(`$"Discard changes and abandon order #{ConfirmDiscardOrderNumber.GetValueOrDefault():D3}?"`, `"This resets the bench working tree and abandons the order. Ignored files are preserved."`, `"Discard and abandon"`)
                              ConfirmRequested+=`ConfirmAbandonAndDiscardAsync` CancelRequested+=`CancelDiscard` />
            </Border>
        </Grid>
    </root>
    """)]
public sealed partial class OrderBoardPage : IQuickMarkupComponent<UIElement>
{
    private OrderBoardState board = null!;
    private bool _hasLoaded;

    private Brush errorBrush => (Brush)global::Microsoft.UI.Xaml.Application.Current.Resources["SystemFillColorCriticalBrush"];
    private Brush dimBrush => (Brush)global::Microsoft.UI.Xaml.Application.Current.Resources["SmokeFillColorDefaultBrush"];
    private Brush dialogBrush => (Brush)global::Microsoft.UI.Xaml.Application.Current.Resources["SolidBackgroundFillColorSecondaryBrush"];
    private Brush divider => (Brush)global::Microsoft.UI.Xaml.Application.Current.Resources["DividerStrokeColorDefaultBrush"];

    private bool IsLoading => board.IsLoading;
    private string? ErrorMessage => board.ErrorMessage;
    private string? ActionError => board.ActionError;
    private long? ConfirmDiscardOrderNumber => board.ConfirmDiscardOrderNumber;
    private IReadOnlyList<OrderCard> Active => board.Active;
    private IReadOnlyList<OrderCard> Planned => board.Planned;
    private bool ShowCreateDialog => board.ShowCreateDialog;
    private string NewOrderTitle
    {
        get => board.NewOrderTitle;
        set => board.NewOrderTitle = value;
    }

    private bool? CreateWithBench
    {
        get => board.CreateWithBench;
        set => board.CreateWithBench = value ?? false;
    }

    private string? CreateError => board.CreateError;
    private bool IsCreating => board.IsCreating;
    private bool ShowStartDialog => board.ShowStartDialog;
    private long StartingOrderNumber => board.StartingOrderNumber;
    private string StartBaseRef
    {
        get => board.StartBaseRef;
        set => board.StartBaseRef = value;
    }

    private string? StartError => board.StartError;
    private bool IsStarting => board.IsStarting;

    private static Visibility Vis(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;

    private IReadOnlyList<string> BaseRefOptions
    {
        get
        {
            var local = board.StartLocalBranches.ToList();
            local.AddRange(board.StartRemoteBranches.Select(remote => remote.FullName));
            return local.Distinct().OrderBy(name => name).ToList();
        }
    }

    [QuickMarkupConstructor]
    private void Ctor(OrderBoardState boardState)
    {
        board = boardState;
        Init(boardState);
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
        await board.CreateAsync();
    }

    private void OpenCreateDialog() => board.OpenCreateDialog();

    private void CloseCreateDialog() => board.CloseCreateDialog();

    private async Task OpenStartDialog(long number)
    {
        await board.OpenStartDialogAsync(number);
    }

    private void CloseStartDialog() => board.CloseStartDialog();

    private void OnStartRefChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is ComboBox { SelectedItem: string selected })
        {
            board.StartBaseRef = selected;
        }
    }

    private async Task StartAsync()
    {
        await board.StartAsync(new StartOrderRequest(board.StartingOrderNumber, board.StartBaseRef));
    }

    private void OpenOrder(OrderCard card) => board.OpenOrderCard(card);

    private async Task ServeConfirmed(OrderCard card)
    {
        await board.FinishAsync(card.Number, FinishDisposition.Served);
    }

    private Task RequestAbandonAsync(OrderCard card) => board.RequestAbandonAsync(card);

    private Task ConfirmAbandonAndDiscardAsync() => board.ConfirmAbandonAndDiscardAsync();

    private void CancelDiscard() => board.CancelDiscard();

    private async Task AbandonPlannedConfirmed(OrderCard card)
    {
        await board.FinishAsync(card.Number, FinishDisposition.Abandoned);
    }
}
