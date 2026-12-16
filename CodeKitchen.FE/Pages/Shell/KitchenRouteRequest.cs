namespace CodeKitchen.FE.Pages.Shell;

public sealed record KitchenRouteRequest(KitchenPage Page, long? OrderNumber, string? ChatSessionId)
{
    public KitchenRouteRequest(KitchenPage page, long? orderNumber)
        : this(page, orderNumber, null)
    {
    }
}
