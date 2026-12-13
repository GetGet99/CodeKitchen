namespace CodeKitchen.FE.State;

[QuickRefs("""
    bool IsLoading = true;
    string? ErrorMessage;
    bool SetupRequired;
    OrderDetail? Detail;
    bool IsServing;
    bool IsAbandoning;
    string? ActionError;
    """)]
public partial class OrderDetailsState
{
    private readonly IOrderApi _orders;
    private readonly OperationFeedState _feed;
    private long _loadGeneration;

    public OrderDetailsState(IOrderApi orders, OperationFeedState feed)
    {
        _orders = orders;
        _feed = feed;
    }

    public async Task LoadAsync(long orderNumber, CancellationToken ct)
    {
        var generation = ++_loadGeneration;
        if (Detail?.Number != orderNumber)
        {
            Detail = null;
        }

        IsLoading = true;
        ErrorMessage = null;
        SetupRequired = false;
        try
        {
            var result = await _orders.GetAsync(orderNumber, ct);
            if (generation != _loadGeneration)
            {
                return;
            }

            if (!result.IsSuccess)
            {
                SetupRequired = result.Error!.Code == KitchenErrorCode.SetupRequired;
                if (!SetupRequired)
                {
                    ErrorMessage = KitchenErrorFormatter.Format(result.Error);
                }

                return;
            }

            Detail = result.Value;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            if (generation == _loadGeneration)
            {
                ErrorMessage = ex.Message;
            }
        }
        finally
        {
            if (generation == _loadGeneration)
            {
                IsLoading = false;
            }
        }
    }

    public async Task<bool> AbandonAndDiscardAsync()
    {
        if (Detail is null)
        {
            return false;
        }

        var number = Detail.Number;
        ActionError = null;
        var ok = await _feed.RunAsync($"Abandoning order #{number:D3} with discard", () => _orders.AbandonAndDiscardAsync(number));
        if (!ok)
        {
            ActionError = _feed.ErrorMessage;
            return false;
        }

        Detail = null;
        return true;
    }

    private async Task<bool> FinishAsync(FinishDisposition disposition)
    {
        if (Detail is null)
        {
            return false;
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
                return false;
            }

            return true;
        }
        finally
        {
            IsServing = false;
            IsAbandoning = false;
        }
    }

    public Task<bool> ServeAsync() => FinishAsync(FinishDisposition.Served);

    public Task<bool> AbandonAsync() => FinishAsync(FinishDisposition.Abandoned);
}
