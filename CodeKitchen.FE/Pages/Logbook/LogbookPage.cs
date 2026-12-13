using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Pages.Logbook;

[QuickMarkup("""
    <root>
        <StackPanel Spacing=`KitchenMetrics.SectionGap`>
            <PageHeading Title="Logbook" Description="Finished orders" />
            <InlineError Message=`ErrorMessage ?? ""` Visibility=`Vis(ErrorMessage is not null)` />
            <Button Content="Retry" AutomationProperties.AutomationId="LogbookRetry"
                    HorizontalAlignment=Left Visibility=`Vis(ErrorMessage is not null)`
                    @Click+=`await RetryAsync()` />
            <LoadingState Label="Loading finished orders…" IsActive=`IsLoading`
                          Visibility=`Vis(IsLoading)` />
            <EmptyState Title="No finished orders yet" Message="Orders you finish will appear here."
                        Visibility=`Vis(Finished.Count == 0 && !IsLoading && ErrorMessage is null)` />
            <StackPanel>
                foreach (OrderCard card in `Finished`; `card.Number`) {
                    <StackPanel>
                        <Grid ColumnSpacing=`KitchenMetrics.ControlGap`
                              Margin=`new Thickness(0,KitchenMetrics.ControlGap,0,KitchenMetrics.ControlGap)`
                              ColumnDefinitions=<>
                            <ColumnDefinition Width=Auto />
                            <ColumnDefinition />
                            <ColumnDefinition Width=Auto />
                        </>>
                            <TextBlock Text=`$"#{card.Number:D3}"` FontWeight=`FontWeights.SemiBold`
                                       VerticalAlignment=Center />
                            <StackPanel Grid.Column=1 Spacing=`KitchenMetrics.CompactGap`
                                        VerticalAlignment=Center>
                                <TextBlock Text=`card.Title` FontWeight=`FontWeights.SemiBold`
                                           TextWrapping=Wrap />
                                <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.ControlGap`>
                                        <OrderStatusLabel Status=`card.Status` />
                                        <TextBlock Visibility=`Vis(card.FinishedAt is not null)`
                                                   Text=`$"Finished {card.FinishedAt:g}"` />
                                    </StackPanel>
                            </StackPanel>
                            <Button Grid.Column=2 Content="Open"
                                    AutomationProperties.AutomationId=`$"LogbookOpen_{card.Number}"`
                                    VerticalAlignment=Center
                                    @Click+=`OpenOrder(card.Number)` />
                        </Grid>
                        <Border Height=1 Background=`theme.Divider.Value` />
                    </StackPanel>
                }
            </StackPanel>
        </StackPanel>
    </root>
    """)]
public sealed partial class LogbookPage : IQuickMarkupComponent<UIElement>
{
    private LogbookState state = null!;

    private KitchenTheme theme = KitchenTheme.Global;

    private bool IsLoading => state.IsLoading;
    private string? ErrorMessage => state.ErrorMessage;
    private IReadOnlyList<OrderCard> Finished => state.Finished;

    private static Visibility Vis(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;
    public event Func<KitchenRouteRequest, Task>? NavigationRequested;

    [QuickMarkupConstructor]
    private void Ctor(LogbookState logbookState)
    {
        state = logbookState;
        Init(logbookState);
    }

    public async Task ActivateAsync(CancellationToken ct)
    {
        await state.LoadAsync(ct);
    }

    private Task RetryAsync() => state.LoadAsync(CancellationToken.None);

    private Task OpenOrder(long number) => RequestNavigationAsync(KitchenPage.Order, number);

    private Task RequestNavigationAsync(KitchenPage page, long? orderNumber) =>
        NavigationRequested is { } navigate
            ? navigate(new KitchenRouteRequest(page, orderNumber))
            : Task.CompletedTask;
}
