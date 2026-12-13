namespace CodeKitchen.FE.State;

[QuickRefs("""
    bool IsLoading = true;
    string? ErrorMessage;
    `IReadOnlyList<RecentKitchen>` Recents = `Array.Empty<RecentKitchen>()`;
    bool IsOpening;
    string? OpenError;
    """)]
public partial class KitchenPickerState
{
    private readonly IKitchenRuntime _runtime;
    private readonly Func<string, Task<KitchenOpenResult>> _openFolder;

    public KitchenPickerState(IKitchenRuntime runtime, Func<string, Task<KitchenOpenResult>> openFolder)
    {
        _runtime = runtime;
        _openFolder = openFolder;
    }

    public async Task LoadRecentAsync(CancellationToken ct)
    {
        IsLoading = true;
        ErrorMessage = null;
        try
        {
            var result = await _runtime.GetRecentAsync(ct);
            if (!result.IsSuccess)
            {
                ErrorMessage = KitchenErrorFormatter.Format(result.Error!);
                return;
            }

            Recents = result.Value!;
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

    public async Task<bool> OpenFolderAsync(string folderPath)
    {
        if (string.IsNullOrWhiteSpace(folderPath))
        {
            OpenError = "Choose a repository folder.";
            return false;
        }

        IsOpening = true;
        OpenError = null;
        try
        {
            var opened = await _openFolder(folderPath.Trim());
            if (opened.Status == KitchenOpenStatus.Opened)
            {
                return true;
            }

            OpenError = opened.Error is { } error
                ? KitchenErrorFormatter.Format(error)
                : "This kitchen is already open in another CodeKitchen window.";
            return false;
        }
        catch (Exception ex)
        {
            OpenError = ex.Message;
            return false;
        }
        finally
        {
            IsOpening = false;
        }
    }
}
