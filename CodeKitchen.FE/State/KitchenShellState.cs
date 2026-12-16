namespace CodeKitchen.FE.State;

public enum KitchenPage
{
    Picker,
    Setup,
    Board,
    Order,
    ChatSession,
    Benches,
    Logbook,
    Settings
}

[QuickRefs("""
    KitchenPage CurrentPage;
    KitchenPage PreviousPage;
    long? SelectedOrderNumber;
    string? SelectedChatSessionId;
    string? KitchenName;
    """)]
public partial class KitchenShellState
{
    public void SetRoute(KitchenPage page, long? orderNumber)
    {
        SetRoute(page, orderNumber, null);
    }

    public void SetRoute(KitchenPage page, long? orderNumber, string? chatSessionId)
    {
        PreviousPage = CurrentPage;
        CurrentPage = page;
        SelectedOrderNumber = orderNumber;
        SelectedChatSessionId = chatSessionId;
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
