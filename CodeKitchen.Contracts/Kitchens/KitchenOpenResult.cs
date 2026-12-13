using CodeKitchen.Contracts.Api;

namespace CodeKitchen.Contracts.Kitchens;

public enum KitchenOpenStatus
{
    Opened,
    ActivatedExistingInstance,
    Failed
}

public sealed record KitchenOpenResult(
    KitchenOpenStatus Status,
    IKitchenSession? Session,
    Common.KitchenError? Error);
