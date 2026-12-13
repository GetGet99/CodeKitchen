namespace CodeKitchen.FE.State;

[QuickRefs("""
    bool IsLoading = true;
    string? ErrorMessage;
    bool SetupRequired;
    `IReadOnlyList<OrderCard>` Finished = `Array.Empty<OrderCard>()`;
    """)]
public partial class LogbookState
{
    private readonly ILogbookApi _logbook;

    public LogbookState(ILogbookApi logbook)
    {
        _logbook = logbook;
    }

    public async Task LoadAsync(CancellationToken ct)
    {
        IsLoading = true;
        ErrorMessage = null;
        SetupRequired = false;
        try
        {
            var result = await _logbook.GetAsync(ct);
            if (!result.IsSuccess)
            {
                SetupRequired = result.Error!.Code == KitchenErrorCode.SetupRequired;
                if (!SetupRequired)
                {
                    ErrorMessage = KitchenErrorFormatter.Format(result.Error);
                }

                return;
            }

            Finished = result.Value!.Finished;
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
}
