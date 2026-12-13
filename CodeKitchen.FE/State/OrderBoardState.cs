namespace CodeKitchen.FE.State;

[QuickRefs("""
    bool IsLoading = true;
    string? ErrorMessage;
    `IReadOnlyList<OrderCard>` Active = `Array.Empty<OrderCard>()`;
    `IReadOnlyList<OrderCard>` Planned = `Array.Empty<OrderCard>()`;
    KitchenCapacity? Capacity;
    string? ActionError;
    long? ConfirmDiscardOrderNumber;
    bool ShowCreateDialog;
    string NewOrderTitle = "";
    bool CreateWithBench;
    bool IsCreating;
    string? CreateError;
    bool ShowStartDialog;
    long StartingOrderNumber;
    string StartBaseRef = "";
    string? SuggestedBaseRef;
    `IReadOnlyList<string>` StartLocalBranches = `Array.Empty<string>()`;
    `IReadOnlyList<RemoteRef>` StartRemoteBranches = `Array.Empty<RemoteRef>()`;
    bool IsStarting;
    string? StartError;
    """)]
public partial class OrderBoardState
{
    private readonly IOrderBoardApi _board;
    private readonly IOrderApi _orders;
    private readonly IGitRefsApi _refs;
    private readonly OperationFeedState _feed;
    private readonly KitchenShellState _shell;
    private readonly ToastsState _toasts;

    public OrderBoardState(IOrderBoardApi board, IOrderApi orders, IGitRefsApi refs, OperationFeedState feed, KitchenShellState shell, ToastsState toasts)
    {
        _board = board;
        _orders = orders;
        _refs = refs;
        _feed = feed;
        _shell = shell;
        _toasts = toasts;
        ConfirmDiscardOrderNumber = null;
    }

    public async Task LoadAsync(CancellationToken ct)
    {
        var result = await _board.GetAsync(ct);
        if (!result.IsSuccess)
        {
            if (result.Error!.Code == KitchenErrorCode.SetupRequired)
            {
                _shell.Navigate(KitchenPage.Setup);
                return;
            }

            ErrorMessage = result.Error.Message;
            return;
        }

        ErrorMessage = null;
        Active = result.Value!.Active;
        Planned = result.Value.Planned;
        Capacity = result.Value.Capacity;
        IsLoading = false;
        _shell.SetKitchen(_shell.KitchenName ?? "Kitchen", result.Value.Capacity.OwnedBenches, result.Value.Capacity.WarningLimit);
    }

    public void OpenCreateDialog()
    {
        NewOrderTitle = "";
        CreateWithBench = false;
        CreateError = null;
        ShowCreateDialog = true;
    }

    public void CloseCreateDialog() => ShowCreateDialog = false;

    public async Task CreateAsync()
    {
        if (string.IsNullOrWhiteSpace(NewOrderTitle))
        {
            CreateError = "Enter an order title.";
            return;
        }

        IsCreating = true;
        CreateError = null;
        try
        {
            var result = await _orders.CreateAsync(new CreateOrderRequest(NewOrderTitle.Trim()), CancellationToken.None);
            if (!result.IsSuccess)
            {
                CreateError = BuildError(result.Error!);
                return;
            }

            var created = result.Value!;
            CloseCreateDialog();
            if (CreateWithBench)
            {
                await StartAsync(new StartOrderRequest(created.Number, null));
            }
            else
            {
                await LoadAsync(CancellationToken.None);
                _toasts.Add($"Order #{created.Number:D3} created.");
            }
        }
        finally
        {
            IsCreating = false;
        }
    }

    public async Task StartAsync(StartOrderRequest request)
    {
        ShowStartDialog = false;
        IsStarting = true;
        StartError = null;
        ActionError = null;
        try
        {
            var ok = await _feed.RunAsync($"Starting order #{request.OrderNumber:D3}", () => _orders.StartAsync(request));
            if (!ok)
            {
                ActionError = _feed.ErrorMessage;
                _toasts.Add(_feed.ErrorMessage ?? "Start failed.");
                return;
            }

            await LoadAsync(CancellationToken.None);
            _toasts.Add($"Order #{request.OrderNumber:D3} is cooking.");
        }
        finally
        {
            IsStarting = false;
        }
    }

    public async Task FinishAsync(long orderNumber, FinishDisposition disposition)
    {
        ActionError = null;
        var label = disposition == FinishDisposition.Served ? "Serving" : "Abandoning";
        var ok = await _feed.RunAsync($"{label} order #{orderNumber:D3}", () => _orders.FinishAsync(new FinishOrderRequest(orderNumber, disposition)));
        if (!ok)
        {
            ActionError = _feed.ErrorMessage;
            _toasts.Add(_feed.ErrorMessage ?? $"{label} failed.");
            return;
        }

        await LoadAsync(CancellationToken.None);
        _toasts.Add($"Order #{orderNumber:D3} {disposition.ToString().ToLowerInvariant()}.");
    }

    public async Task RequestAbandonAsync(OrderCard card)
    {
        if (card.Bench?.Health == BenchHealth.Ok)
        {
            await FinishAsync(card.Number, FinishDisposition.Abandoned);
            return;
        }

        ConfirmDiscardOrderNumber = card.Number;
    }

    public void CancelDiscard() => ConfirmDiscardOrderNumber = null;

    public async Task ConfirmAbandonAndDiscardAsync()
    {
        if (ConfirmDiscardOrderNumber is not { } orderNumber)
        {
            return;
        }

        ConfirmDiscardOrderNumber = null;
        await AbandonAndDiscardAsync(orderNumber);
    }

    private async Task AbandonAndDiscardAsync(long orderNumber)
    {
        ActionError = null;
        var ok = await _feed.RunAsync($"Abandoning order #{orderNumber:D3} with discard", () => _orders.AbandonAndDiscardAsync(orderNumber));
        if (!ok)
        {
            ActionError = _feed.ErrorMessage;
            _toasts.Add(_feed.ErrorMessage ?? "Abandon with discard failed.");
            return;
        }

        await LoadAsync(CancellationToken.None);
        _toasts.Add($"Order #{orderNumber:D3} abandoned.");
    }

    public async Task OpenStartDialogAsync(long orderNumber)
    {
        StartingOrderNumber = orderNumber;
        StartError = null;
        var refs = await _refs.GetAsync(CancellationToken.None);
        if (refs.IsSuccess)
        {
            StartLocalBranches = refs.Value!.LocalBranches;
            StartRemoteBranches = refs.Value.RemoteBranches;
            SuggestedBaseRef = refs.Value.DefaultBaseRef ?? refs.Value.SuggestedDefaultRef ?? refs.Value.LocalBranches.FirstOrDefault() ?? "";
            StartBaseRef = SuggestedBaseRef;
        }

        ShowStartDialog = true;
    }

    public void CloseStartDialog() => ShowStartDialog = false;

    public void OpenOrderCard(OrderCard card) => _shell.OpenOrder(card.Number);

    private static string BuildError(KitchenError error) =>
        string.IsNullOrWhiteSpace(error.Hint) ? error.Message : $"{error.Message} {error.Hint}";
}
