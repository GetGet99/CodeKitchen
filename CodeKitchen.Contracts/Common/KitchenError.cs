namespace CodeKitchen.Contracts.Common;

public sealed record KitchenError(
    KitchenErrorCode Code,
    string Message,
    string? Detail,
    string? Hint,
    long? OperationId);
