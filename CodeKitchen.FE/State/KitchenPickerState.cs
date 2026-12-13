namespace CodeKitchen.FE.State;

[QuickRefs("""
    bool IsLoading = true;
    string? ErrorMessage;
    `IReadOnlyList<RecentKitchen>` Recents = `Array.Empty<RecentKitchen>()`;
    string FolderPath = "";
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
        var result = await _runtime.GetRecentAsync(ct);
        IsLoading = false;
        if (!result.IsSuccess)
        {
            ErrorMessage = result.Error!.Message;
            return;
        }

        Recents = result.Value!;
    }

    public async Task<bool> OpenFolderAsync()
    {
        if (string.IsNullOrWhiteSpace(FolderPath))
        {
            OpenError = "Enter a repository folder path.";
            return false;
        }

        IsOpening = true;
        OpenError = null;
        try
        {
            var opened = await _openFolder(FolderPath.Trim());
            if (opened.Status == KitchenOpenStatus.Opened)
            {
                return true;
            }

            OpenError = opened.Error?.Message
                ?? "This kitchen is already open in another CodeKitchen window.";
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
