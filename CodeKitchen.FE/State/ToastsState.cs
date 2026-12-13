namespace CodeKitchen.FE.State;

[QuickRefs("""
    string? LatestMessage;
    """)]
public partial class ToastsState : IDisposable, IAsyncDisposable
{
    private readonly List<Task> _pendingExpirations = [];
    private CancellationTokenSource? _expirationCts;
    private Task? _expirationTask;

    public void Add(string message)
    {
        _pendingExpirations.RemoveAll(task => task.IsCompleted);
        _expirationCts?.Cancel();
        _expirationCts?.Dispose();
        _expirationCts = new CancellationTokenSource();
        LatestMessage = message;
        _expirationTask = RemoveAfterAsync(message, _expirationCts.Token);
        _pendingExpirations.Add(_expirationTask);
    }

    public void Clear()
    {
        _expirationCts?.Cancel();
        LatestMessage = null;
    }

    private async Task RemoveAfterAsync(string message, CancellationToken ct)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(4), ct);
            if (LatestMessage == message)
            {
                LatestMessage = null;
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
    }

    public async ValueTask DisposeAsync()
    {
        _expirationCts?.Cancel();
        await Task.WhenAll(_pendingExpirations);

        _expirationCts?.Dispose();
        _expirationCts = null;
    }

    public void Dispose()
    {
        _expirationCts?.Cancel();
        _expirationCts?.Dispose();
        _expirationCts = null;
    }
}
