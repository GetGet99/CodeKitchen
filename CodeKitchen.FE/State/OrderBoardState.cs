namespace CodeKitchen.FE.State;

[QuickRefs("""
    bool IsLoading = true;
    string? ErrorMessage;
    `IReadOnlyList<OrderCard>` Active = `Array.Empty<OrderCard>()`;
    `IReadOnlyList<OrderCard>` Planned = `Array.Empty<OrderCard>()`;
    KitchenCapacity? Capacity;
    string? ActionError;
    string NewOrderTitle = "";
    bool CreateWithBench;
    string? CreateError;
    long StartingOrderNumber;
    string StartBaseRef = "";
    `IReadOnlyList<string>` StartLocalBranches = `Array.Empty<string>()`;
    `IReadOnlyList<RemoteRef>` StartRemoteBranches = `Array.Empty<RemoteRef>()`;
    """)]
public partial class OrderBoardState
{
    private readonly IOrderBoardApi _board;
    private readonly IOrderApi _orders;
    private readonly IGitRefsApi _refs;
    private readonly IWorkspaceApi _workspace;
    private readonly OperationFeedState _feed;
    private readonly KitchenShellState _shell;
    private readonly ToastsState _toasts;

    public OrderBoardState(IOrderBoardApi board, IOrderApi orders, IGitRefsApi refs, IWorkspaceApi workspace, OperationFeedState feed, KitchenShellState shell, ToastsState toasts)
    {
        _board = board;
        _orders = orders;
        _refs = refs;
        _workspace = workspace;
        _feed = feed;
        _shell = shell;
        _toasts = toasts;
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
    }

    public bool ValidateCreate()
    {
        CreateError = string.IsNullOrWhiteSpace(NewOrderTitle) ? "Enter an order title." : null;
        return CreateError is null;
    }

    public async Task CreateAsync()
    {
        if (!ValidateCreate())
        {
            return;
        }

        ActionError = null;
        var result = await _orders.CreateAsync(new CreateOrderRequest(NewOrderTitle.Trim()), CancellationToken.None);
        if (!result.IsSuccess)
        {
            ActionError = BuildError(result.Error!);
            _toasts.Add(ActionError);
            return;
        }

        var created = result.Value!;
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

    public async Task StartAsync(StartOrderRequest request)
    {
        ActionError = null;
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

    public async Task AbandonAndDiscardAsync(long orderNumber)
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
        var refs = await _refs.GetAsync(CancellationToken.None);
        if (refs.IsSuccess)
        {
            StartLocalBranches = refs.Value!.LocalBranches;
            StartRemoteBranches = refs.Value.RemoteBranches;
            StartBaseRef = refs.Value.DefaultBaseRef
                ?? refs.Value.SuggestedDefaultRef
                ?? refs.Value.LocalBranches.FirstOrDefault()
                ?? "";
        }
    }

    public void OpenOrderCard(OrderCard card) => _shell.OpenOrder(card.Number);

    public async Task OpenBenchAsync(long benchNumber, WorkspaceTarget target)
    {
        ActionError = null;
        var result = await _workspace.OpenBenchAsync(benchNumber, target);
        if (result.IsSuccess)
        {
            return;
        }

        ActionError = BuildError(result.Error!);
        _toasts.Add(ActionError);
    }

    private static string BuildError(KitchenError error) =>
        string.IsNullOrWhiteSpace(error.Hint) ? error.Message : $"{error.Message} {error.Hint}";
}
