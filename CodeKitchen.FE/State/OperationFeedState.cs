namespace CodeKitchen.FE.State;

[QuickRefs("""
    bool IsRunning;
    string? CurrentLabel;
    string? LogTail;
    string? ErrorMessage;
    bool ShowLog;
    """)]
public partial class OperationFeedState
{
    private readonly IOperationApi _operations;
    private readonly IKitchenEvents _events;
    private CancellationTokenSource? _eventsCts;
    private Task? _eventLoop;
    private long _lastOperationId;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public OperationFeedState(IOperationApi operations, IKitchenEvents events)
    {
        _operations = operations;
        _events = events;
    }

    public void StartEvents()
    {
        _eventsCts = new CancellationTokenSource();
        _eventLoop = RunEventLoopAsync(_eventsCts.Token);
    }

    public async Task StopEventsAsync()
    {
        if (_eventsCts is not { } cts)
        {
            return;
        }

        cts.Cancel();
        try
        {
            if (_eventLoop is not null)
            {
                await _eventLoop;
            }
        }
        finally
        {
            cts.Dispose();
            _eventsCts = null;
            _eventLoop = null;
        }
    }

    public async Task<bool> RunAsync(string label, Func<Task<Result>> operation)
    {
        await _gate.WaitAsync();
        try
        {
            IsRunning = true;
            CurrentLabel = label;
            ErrorMessage = null;
            LogTail = null;

            var result = await operation();
            if (!result.IsSuccess)
            {
                ErrorMessage = BuildError(result.Error!);
                if (result.Error!.OperationId is { } operationId)
                {
                    _lastOperationId = operationId;
                    await RefreshLogAsync(operationId);
                }

                return false;
            }

            if (_lastOperationId > 0)
            {
                await RefreshLogAsync(_lastOperationId);
            }

            return true;
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            return false;
        }
        finally
        {
            IsRunning = false;
            CurrentLabel = null;
            _gate.Release();
        }
    }

    public async Task<bool> RunAsync(string label, Func<Task<Result<OrderDetail>>> operation) =>
        await RunAsync(label, () => Wrap(operation));

    private static async Task<Result> Wrap(Func<Task<Result<OrderDetail>>> operation)
    {
        var result = await operation();
        return result.IsSuccess
            ? Result.Ok()
            : Result.Fail(result.Error!);
    }

    private async Task RunEventLoopAsync(CancellationToken ct)
    {
        try
        {
            await foreach (var evt in _events.ReadAllAsync(ct))
            {
                if (evt is OperationChanged changed)
                {
                    _lastOperationId = changed.OperationId;
                    await RefreshLogAsync(changed.OperationId);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private async Task RefreshLogAsync(long operationId)
    {
        var result = await _operations.GetAsync(operationId, CancellationToken.None);
        if (result.IsSuccess && result.Value is { } info)
        {
            LogTail = info.LogTail;
        }
    }

    private static string BuildError(KitchenError error) =>
        string.IsNullOrWhiteSpace(error.Hint) ? error.Message : $"{error.Message} {error.Hint}";
}
