namespace CodeKitchen.FE.State;

[QuickRefs("""
    bool IsLoading = true;
    string? ErrorMessage;
    `IReadOnlyList<BenchInfo>` Benches = `Array.Empty<BenchInfo>()`;
    KitchenCapacity? Capacity;
    bool IsRemovingAll;
    string? RemovalReport;
    string? ActionError;
    long? ConfirmRemovalBench;
    long? ConfirmReleaseBench;
    """)]
public partial class BenchesState
{
    private readonly IBenchApi _benches;
    private readonly OperationFeedState _feed;
    private readonly KitchenShellState _shell;

    private readonly ToastsState _toasts;

    public BenchesState(IBenchApi benches, OperationFeedState feed, KitchenShellState shell, ToastsState toasts)
    {
        _benches = benches;
        _feed = feed;
        _shell = shell;
        _toasts = toasts;
    }

    public async Task LoadAsync(CancellationToken ct)
    {
        var result = await _benches.GetAsync(ct);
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
        Benches = result.Value!.Benches;
        Capacity = result.Value.Capacity;
        IsLoading = false;
    }

    public async Task RecheckAsync(long benchNumber)
    {
        ActionError = null;
        var result = await _benches.RecheckAsync(benchNumber, CancellationToken.None);
        if (!result.IsSuccess)
        {
            ActionError = result.Error!.Message;
            _toasts.Add(result.Error.Message);
            return;
        }

        await LoadAsync(CancellationToken.None);
    }

    public async Task RemoveAsync(long benchNumber)
    {
        ConfirmRemovalBench = null;
        ActionError = null;
        var ok = await _feed.RunAsync($"Removing bench {benchNumber:D2}", () => _benches.RemoveAsync(benchNumber));
        if (!ok)
        {
            ActionError = _feed.ErrorMessage;
            _toasts.Add(_feed.ErrorMessage ?? "Removal failed.");
            return;
        }

        await LoadAsync(CancellationToken.None);
        _toasts.Add($"Bench {benchNumber:D2} removed.");
    }

    public async Task ReleaseOwnershipAsync(long benchNumber)
    {
        ConfirmReleaseBench = null;
        ActionError = null;
        var ok = await _feed.RunAsync($"Releasing bench {benchNumber:D2}", () => _benches.ReleaseOwnershipAsync(benchNumber));
        if (!ok)
        {
            ActionError = _feed.ErrorMessage;
            _toasts.Add(_feed.ErrorMessage ?? "Release failed.");
            return;
        }

        await LoadAsync(CancellationToken.None);
        _toasts.Add($"Bench {benchNumber:D2} released.");
    }

    public async Task RemoveUnusedAsync()
    {
        IsRemovingAll = true;
        RemovalReport = null;
        ActionError = null;
        try
        {
            var result = await _benches.RemoveUnusedAsync();
            if (!result.IsSuccess)
            {
                ActionError = BuildError(result.Error!);
                return;
            }

            var removed = result.Value!.Results.Count(item => item.Removed);
            var failed = result.Value.Results.Count(item => !item.Removed);
            RemovalReport = $"Removed {removed} bench(es)" + (failed > 0 ? $"; {failed} could not be removed." : ".");
        }
        finally
        {
            IsRemovingAll = false;
            await LoadAsync(CancellationToken.None);
        }
    }

    public void OpenOrder(long orderNumber) => _shell.OpenOrder(orderNumber);

    private static string BuildError(KitchenError error) =>
        string.IsNullOrWhiteSpace(error.Hint) ? error.Message : $"{error.Message} {error.Hint}";
}
