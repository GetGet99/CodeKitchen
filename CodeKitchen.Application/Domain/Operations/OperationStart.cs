using CodeKitchen.Application.Domain.Operations;

namespace CodeKitchen.Application.Domain.Operations;

public sealed record OperationStart(
    OperationKind Kind,
    long? OrderNumber,
    long? BenchNumber,
    string? RecoveryJson);

public sealed record OperationHandle(long Id, string LogPath);
