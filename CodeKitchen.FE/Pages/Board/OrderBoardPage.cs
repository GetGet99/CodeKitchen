using CodeKitchen.FE;
using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Pages.Board;

[QuickMarkup("""
    <root>
        <Grid>
            <StackPanel Spacing=`KitchenMetrics.SectionGap`>
                <PageHeading Title="Order Board" />
                <InlineError Message=`ErrorMessage ?? ""`
                             Visibility=`Vis(ErrorMessage is not null)` />
                <Button Content="Retry" AutomationProperties.AutomationId="BoardRetry"
                        HorizontalAlignment=Left Visibility=`Vis(ErrorMessage is not null)`
                        @Click+=`await RetryAsync()` />
                <LoadingState Label="Loading orders…"
                              IsActive=`IsLoading` Visibility=`Vis(IsLoading)` />
                if (`Active.Count > 0`) {
                    <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                        <SectionHeading Title="Active orders" />
                        <WrapPanel>
                            foreach (OrderCard card in `Active`; `card.Number`) {
                                <ActiveOrderCard Card=`card`
                                                 ChatStatus=`board.GetChatStatus(card.Number)`
                                                 OpenRequested+=`OpenOrderAsync`
                                                 WorkspaceRequested+=`OpenWorkspaceAsync`
                                                 ServeRequested+=`ServeConfirmed`
                                                 AbandonRequested+=`RequestAbandonAsync` />
                            }
                        </WrapPanel>
                    </StackPanel>
                }
                if (`Planned.Count > 0`) {
                    <StackPanel Spacing=`KitchenMetrics.ControlGap`>
                        <SectionHeading Title="Planned orders" />
                        <WrapPanel>
                            foreach (OrderCard card in `Planned`; `card.Number`) {
                                <PlannedOrderCard Card=`card`
                                                  CanStart=`CanStart`
                                                  OpenRequested+=`OpenOrderAsync`
                                                  StartRequested+=`StartDefaultBaseAsync`
                                                  StartWithBaseRequested+=`StartOrderAsync`
                                                  AbandonRequested+=`AbandonPlannedConfirmedAsync` />
                            }
                        </WrapPanel>
                    </StackPanel>
                }
                if (`Active.Count == 0 && Planned.Count == 0 && !IsLoading && ErrorMessage is null`) {
                    <EmptyState Title="No orders yet" Message="Create an order to start managing work in this kitchen." />
                }
                <Button Content="New order" AutomationProperties.AutomationId="NewOrder"
                        HorizontalAlignment=Left
                        @Click+=`await CreateOrderAsync()` />
                <InlineError Message=`ActionError ?? ""` Visibility=`Vis(ActionError is not null)` />
            </StackPanel>
        </Grid>
    </root>
    """)]
public sealed partial class OrderBoardPage : IQuickMarkupComponent<UIElement>
{
    private OrderBoardState board = null!;
    private WindowDialogService dialogs = null!;
    private ToastsState toasts = null!;

    private bool IsLoading => board.IsLoading;
    private string? ErrorMessage => board.ErrorMessage;
    private string? ActionError => board.ActionError;
    private IReadOnlyList<OrderCard> Active => board.Active;
    private IReadOnlyList<OrderCard> Planned => board.Planned;
    private bool CanStart => board.Capacity is { } capacity
        && (capacity.AvailableBenches > 0 || capacity.OwnedBenches < capacity.MaxLimit);

    private static Visibility Vis(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;
    public event Func<KitchenRouteRequest, Task>? NavigationRequested;

    [QuickMarkupConstructor]
    private void Ctor(
        OrderBoardState boardState,
        WindowDialogService windowDialogs,
        ToastsState toastState)
    {
        board = boardState;
        dialogs = windowDialogs;
        toasts = toastState;
        Init(boardState, windowDialogs, toastState);
    }

    public async Task ActivateAsync(CancellationToken ct)
    {
        await board.LoadAsync(ct);
    }

    private Task RetryAsync() => board.LoadAsync(CancellationToken.None);

    private async Task CreateOrderAsync()
    {
        var form = new CreateOrderForm("", false);
        var dialog = new ContentDialog
        {
            Title = "New order",
            Content = form.MarkupNode,
            PrimaryButtonText = "Create",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary
        };
        dialog.PrimaryButtonClick += (_, args) =>
        {
            var titleIsValid = !string.IsNullOrWhiteSpace(form.Title);
            form.ValidationMessage = titleIsValid ? null : "Enter an order title.";
            args.Cancel = !titleIsValid;
        };
        try
        {
            if (await dialogs.ShowAsync(dialog) == ContentDialogResult.Primary)
            {
                if (await board.CreateAsync(form.Title, form.CreateWithBench))
                {
                    toasts.Add(form.CreateWithBench ? "Order created and started." : "Order created.");
                }
            }
        }
        finally
        {
            form.DisposeEffects();
        }
    }

    private async Task StartOrderAsync(long number)
    {
        if (!await board.OpenStartDialogAsync(number))
        {
            return;
        }

        var baseRefOptions = board.StartLocalBranches
            .Concat(board.StartRemoteBranches.Select(remote => remote.FullName))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var form = new StartOrderForm(board.StartBaseRef, baseRefOptions);
        var dialog = new ContentDialog
        {
            Title = $"Start order #{board.StartingOrderNumber:D3}",
            Content = form.MarkupNode,
            PrimaryButtonText = "Start",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary
        };
        try
        {
            if (await dialogs.ShowAsync(dialog) == ContentDialogResult.Primary)
            {
                board.StartBaseRef = form.SelectedBaseRef;
                if (await board.StartAsync(new StartOrderRequest(board.StartingOrderNumber, board.StartBaseRef)))
                {
                    toasts.Add($"Order #{board.StartingOrderNumber:D3} is cooking.");
                }
            }
        }
        finally
        {
            form.DisposeEffects();
        }
    }

    private Task OpenOrderAsync(long number) => RequestNavigationAsync(KitchenPage.Order, number);

    private Task RequestNavigationAsync(KitchenPage page, long? orderNumber) =>
        NavigationRequested is { } navigate
            ? navigate(new KitchenRouteRequest(page, orderNumber))
            : Task.CompletedTask;

    private async Task StartDefaultBaseAsync(long number)
    {
        if (await board.StartAsync(new StartOrderRequest(number, null)))
        {
            toasts.Add($"Order #{number:D3} is cooking.");
        }
    }

    private async Task OpenWorkspaceAsync(BenchRef bench, WorkspaceTarget target)
    {
        await board.OpenBenchAsync(bench, target);
    }

    private async Task ServeConfirmed(OrderCard card)
    {
        if (card.Bench is not null && !await ConfirmTerminalShutdownAsync(card, "Serve"))
        {
            return;
        }

        if (await board.FinishAsync(card.Number, FinishDisposition.Served))
        {
            toasts.Add($"Order #{card.Number:D3} served.");
        }
    }

    private async Task RequestAbandonAsync(OrderCard card)
    {
        if (card.Bench?.Health == BenchHealth.Ok)
        {
            if (!await ConfirmTerminalShutdownAsync(card, "Abandon"))
            {
                return;
            }

            if (await board.FinishAsync(card.Number, FinishDisposition.Abandoned))
            {
                toasts.Add($"Order #{card.Number:D3} abandoned.");
            }

            return;
        }

        var discardMessage = card.Bench is null
            ? "This resets the bench working tree and abandons the order. Ignored files are preserved."
            : "This resets the bench working tree and abandons the order. Ignored files are preserved. "
                + "Integrated terminal processes for this order will be stopped.";
        var dialog = new ContentDialog
        {
            Title = $"Discard changes and abandon order #{card.Number:D3}?",
            Content = new TextBlock
            {
                Text = discardMessage,
                TextWrapping = TextWrapping.Wrap
            },
            PrimaryButtonText = "Discard and abandon",
            SecondaryButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Secondary
        };
        AutomationProperties.SetAutomationId(dialog, $"BoardDiscardConfirmation_{card.Number}");
        if (await dialogs.ShowAsync(dialog) == ContentDialogResult.Primary)
        {
            if (await board.AbandonAndDiscardAsync(card.Number))
            {
                toasts.Add($"Order #{card.Number:D3} abandoned.");
            }
        }
    }

    private async Task AbandonPlannedConfirmedAsync(long number)
    {
        if (await board.FinishAsync(number, FinishDisposition.Abandoned))
        {
            toasts.Add($"Order #{number:D3} abandoned.");
        }
    }

    private async Task<bool> ConfirmTerminalShutdownAsync(OrderCard card, string action)
    {
        var dialog = new ContentDialog
        {
            Title = $"{action} order #{card.Number:D3}?",
            Content = new TextBlock
            {
                Text = $"Integrated terminal processes for this order will be stopped before bench "
                    + $"{card.Bench!.Number:D2} is released.",
                TextWrapping = TextWrapping.Wrap
            },
            PrimaryButtonText = action,
            SecondaryButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Secondary
        };
        AutomationProperties.SetAutomationId(dialog, $"Board{action}Confirmation_{card.Number}");
        return await dialogs.ShowAsync(dialog) == ContentDialogResult.Primary;
    }
}
