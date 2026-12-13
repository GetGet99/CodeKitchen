namespace CodeKitchen.FE.State;

[QuickRefs("""
    bool IsLoading = true;
    string? ErrorMessage;
    OrderDetail? Detail;
    bool IsServing;
    bool IsAbandoning;
    bool ConfirmDiscard;
    string? ActionError;
    """)]
public partial class OrderDetailsState
{
    private readonly IOrderApi _orders;
    private readonly OperationFeedState _feed;
    private readonly KitchenShellState _shell;
    private readonly ToastsState _toasts;

    public OrderDetailsState(IOrderApi orders, OperationFeedState feed, KitchenShellState shell, ToastsState toasts)
    {
        _orders = orders;
        _feed = feed;
        _shell = shell;
        _toasts = toasts;
    }

    public async Task LoadAsync(long orderNumber, CancellationToken ct)
    {
        IsLoading = true;
        ErrorMessage = null;
        var result = await _orders.GetAsync(orderNumber, ct);
        IsLoading = false;
        if (!result.IsSuccess)
        {
            ErrorMessage = result.Error!.Message;
            return;
        }

        Detail = result.Value;
    }

    public async Task ServeAsync()
    {
        await FinishAsync(FinishDisposition.Served);
    }

    public Task AbandonAsync() => FinishAsync(FinishDisposition.Abandoned);

    public void RequestAbandonAndDiscard() => ConfirmDiscard = true;

    public async Task AbandonAndDiscardAsync()
    {
        if (!ConfirmDiscard || Detail is null)
        {
            return;
        }

        ConfirmDiscard = false;
        var number = Detail.Number;
        ActionError = null;
        var ok = await _feed.RunAsync($"Abandoning order #{number:D3} with discard", () => _orders.AbandonAndDiscardAsync(number));
        if (!ok)
        {
            ActionError = _feed.ErrorMessage;
            _toasts.Add(_feed.ErrorMessage ?? "Abandon with discard failed.");
            return;
        }

        Detail = null;
        _toasts.Add($"Order #{number:D3} abandoned.");
        _shell.BackToBoard();
    }

    private async Task FinishAsync(FinishDisposition disposition)
    {
        if (Detail is null)
        {
            return;
        }

        var number = Detail.Number;
        IsServing = disposition == FinishDisposition.Served;
        IsAbandoning = disposition == FinishDisposition.Abandoned;
        ActionError = null;
        try
        {
            var label = disposition == FinishDisposition.Served ? "Serving" : "Abandoning";
            var ok = await _feed.RunAsync($"{label} order #{number:D3}", () => _orders.FinishAsync(new FinishOrderRequest(number, disposition)));
            if (!ok)
            {
                ActionError = _feed.ErrorMessage;
                _toasts.Add(_feed.ErrorMessage ?? $"{label} failed.");
                return;
            }

            _toasts.Add($"Order #{number:D3} {disposition.ToString().ToLowerInvariant()}.");
            _shell.BackToBoard();
        }
        finally
        {
            IsServing = false;
            IsAbandoning = false;
        }
    }
}
