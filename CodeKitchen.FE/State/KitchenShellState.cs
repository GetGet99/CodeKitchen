namespace CodeKitchen.FE.State;

public enum KitchenPage
{
    Picker,
    Setup,
    Board,
    Order,
    Benches,
    Logbook,
    Settings
}

[QuickRefs("""
    KitchenPage CurrentPage;
    KitchenPage PreviousPage;
    long? SelectedOrderNumber;
    string? KitchenName;
    bool CapacityWarning;
    string? CapacityWarningText;
    """)]
public partial class KitchenShellState
{
    public event Action<KitchenPage>? NavigationChanged;

    public void Navigate(KitchenPage page)
    {
        PreviousPage = CurrentPage;
        CurrentPage = page;
        NavigationChanged?.Invoke(page);
    }

    public void OpenOrder(long orderNumber)
    {
        SelectedOrderNumber = orderNumber;
        Navigate(KitchenPage.Order);
    }

    public void BackToBoard()
    {
        SelectedOrderNumber = null;
        Navigate(KitchenPage.Board);
    }

    public void SetKitchen(string name, int ownedBenches, int warningLimit)
    {
        KitchenName = name;
        CapacityWarning = ownedBenches >= warningLimit;
        CapacityWarningText = $"{ownedBenches} of {warningLimit} bench limit reached";
    }

    public void ClearKitchen()
    {
        KitchenName = null;
        SelectedOrderNumber = null;
        CapacityWarning = false;
        CapacityWarningText = null;
        Navigate(KitchenPage.Picker);
    }
}
