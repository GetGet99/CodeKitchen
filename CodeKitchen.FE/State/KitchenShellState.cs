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
    """)]
public partial class KitchenShellState
{
    public void SetRoute(KitchenPage page, long? orderNumber)
    {
        PreviousPage = CurrentPage;
        CurrentPage = page;
        SelectedOrderNumber = orderNumber;
    }

    public void SetKitchen(string name)
    {
        KitchenName = name;
    }

    public void ClearKitchen()
    {
        KitchenName = null;
        SetRoute(KitchenPage.Picker, null);
    }
}
