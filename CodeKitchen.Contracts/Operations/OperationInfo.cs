namespace CodeKitchen.Contracts.Operations;

public sealed record OperationInfo(
    long Id,
    string Kind,
    string State,
    string? LogTail,
    string? ErrorMessage,
    DateTimeOffset StartedAt,
    DateTimeOffset? FinishedAt);
