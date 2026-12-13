namespace CodeKitchen.FE.State;

[QuickRefs("""
    `ReactiveList<string>` Items = `new()`;
    """)]
public partial class ToastsState : IDisposable, IAsyncDisposable
{
    private readonly CancellationTokenSource _cts = new();
    private readonly List<Task> _pendingRemovals = [];

    public void Add(string message)
    {
        _pendingRemovals.RemoveAll(task => task.IsCompleted);
        Items.Add(message);
        _pendingRemovals.Add(RemoveAfterAsync(message));
    }

    private async Task RemoveAfterAsync(string message)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(4), _cts.Token);
            Items.Remove(message);
        }
        catch (OperationCanceledException)
        {
        }
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        await Task.WhenAll(_pendingRemovals);
        _cts.Dispose();
    }

    public void Dispose()
    {
        _cts.Cancel();
        _cts.Dispose();
    }
}
