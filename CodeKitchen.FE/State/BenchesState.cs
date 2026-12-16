namespace CodeKitchen.FE.State;

[QuickRefs("""
    bool IsLoading = true;
    string? ErrorMessage;
    bool SetupRequired;
    `IReadOnlyList<BenchInfo>` Benches = `Array.Empty<BenchInfo>()`;
    KitchenCapacity? Capacity;
    bool IsRemovingAll;
    `IReadOnlyList<BenchRemovalResult>` RemovalResults = `Array.Empty<BenchRemovalResult>()`;
    string? ActionError;
    """)]
public partial class BenchesState
{
    private readonly IBenchApi _benches;
    private readonly IWorkspaceApi _workspace;
    private readonly OperationFeedState _feed;


    public BenchesState(IBenchApi benches, IWorkspaceApi workspace, OperationFeedState feed)
    {
        _benches = benches;
        _workspace = workspace;
        _feed = feed;
    }

    public async Task LoadAsync(CancellationToken ct)
    {
        IsLoading = true;
        ErrorMessage = null;
        SetupRequired = false;
        try
        {
            var result = await _benches.GetAsync(ct);
            if (!result.IsSuccess)
            {
                SetupRequired = result.Error!.Code == KitchenErrorCode.SetupRequired;
                if (!SetupRequired)
                {
                    ErrorMessage = KitchenErrorFormatter.Format(result.Error);
                }

                return;
            }

            Benches = result.Value!.Benches;
            Capacity = result.Value.Capacity;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsLoading = false;
        }
    }

    public async Task RecheckAsync(long benchNumber)
    {
        ActionError = null;
        var result = await _benches.RecheckAsync(benchNumber, CancellationToken.None);
        if (!result.IsSuccess)
        {
            ActionError = KitchenErrorFormatter.Format(result.Error!);
            return;
        }

        await LoadAsync(CancellationToken.None);
    }

    public async Task OpenBenchAsync(BenchRef bench, WorkspaceTarget target)
    {
        ActionError = null;
        var result = await _workspace.OpenBenchAsync(bench, target);
        if (!result.IsSuccess)
        {
            ActionError = KitchenErrorFormatter.Format(result.Error!);
        }
    }

    public async Task<bool> RemoveAsync(long benchNumber, bool force)
    {
        ActionError = null;
        var ok = await _feed.RunAsync(
            force ? $"Force removing bench {benchNumber:D2}" : $"Removing bench {benchNumber:D2}",
            () => _benches.RemoveAsync(new BenchRemovalRequest(benchNumber, force)));
        if (!ok)
        {
            ActionError = _feed.ErrorMessage;
            return false;
        }

        await LoadAsync(CancellationToken.None);
        return true;
    }

    public async Task<bool> RemoveWithConfirmationAsync(
        BenchInfo bench,
        Func<BenchRemovalPrompt, Task<bool>> confirm)
    {
        var prompt = BenchRemovalPrompt.For(bench);
        if (!await confirm(prompt))
        {
            return false;
        }

        return await RemoveAsync(bench.Number, prompt.Force);
    }

    public async Task<bool> ReleaseOwnershipAsync(long benchNumber)
    {
        ActionError = null;
        var ok = await _feed.RunAsync($"Releasing bench {benchNumber:D2}", () => _benches.ReleaseOwnershipAsync(benchNumber));
        if (!ok)
        {
            ActionError = _feed.ErrorMessage;
            return false;
        }

        await LoadAsync(CancellationToken.None);
        return true;
    }

    public async Task RemoveUnusedAsync()
    {
        IsRemovingAll = true;
        RemovalResults = Array.Empty<BenchRemovalResult>();
        ActionError = null;
        try
        {
            var result = await _benches.RemoveUnusedAsync();
            if (!result.IsSuccess)
            {
                ActionError = KitchenErrorFormatter.Format(result.Error!);
                return;
            }

            RemovalResults = result.Value!.Results;
        }
        finally
        {
            IsRemovingAll = false;
            await LoadAsync(CancellationToken.None);
        }
    }

}
