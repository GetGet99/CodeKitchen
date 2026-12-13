namespace CodeKitchen.FE.State;

[QuickRefs("""
    bool IsLoading = true;
    string? ErrorMessage;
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
        var result = await _logbook.GetAsync(ct);
        if (!result.IsSuccess)
        {
            if (result.Error!.Code == KitchenErrorCode.SetupRequired)
            {
                return;
            }

            ErrorMessage = result.Error.Message;
            return;
        }

        ErrorMessage = null;
        Finished = result.Value!.Finished;
        IsLoading = false;
    }
}
