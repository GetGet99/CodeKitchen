namespace CodeKitchen.Application.Domain.Operations;

public enum OperationKind
{
    BenchActivation,
    BenchPreparation,
    BenchRelease,
    BenchRemoval
}

public enum OperationState
{
    Running,
    Succeeded,
    Failed,
    Interrupted
}

public sealed class OperationRecord
{
    private OperationRecord(
        long id,
        OperationKind kind,
        long? orderNumber,
        long? benchNumber,
        OperationState state,
        DateTimeOffset startedAt,
        DateTimeOffset? finishedAt,
        string logPath,
        string? logTail,
        string? errorCode,
        string? errorMessage,
        string? recoveryJson)
    {
        Id = id;
        Kind = kind;
        OrderNumber = orderNumber;
        BenchNumber = benchNumber;
        State = state;
        StartedAt = startedAt;
        FinishedAt = finishedAt;
        LogPath = logPath;
        LogTail = logTail;
        ErrorCode = errorCode;
        ErrorMessage = errorMessage;
        RecoveryJson = recoveryJson;
    }

    public long Id { get; internal set; }

    public OperationKind Kind { get; }

    public long? OrderNumber { get; }

    public long? BenchNumber { get; }

    public OperationState State { get; private set; }

    public DateTimeOffset StartedAt { get; }

    public DateTimeOffset? FinishedAt { get; private set; }

    public string LogPath { get; internal set; }

    public string? LogTail { get; internal set; }

    public string? ErrorCode { get; private set; }

    public string? ErrorMessage { get; private set; }

    public string? RecoveryJson { get; }

    public static OperationRecord New(
        OperationKind kind,
        long? orderNumber,
        long? benchNumber,
        string logPath,
        string? recoveryJson,
        DateTimeOffset now) =>
        new(0, kind, orderNumber, benchNumber, OperationState.Running, now, null, logPath, null, null, null, recoveryJson);

    public static OperationRecord Rehydrate(
        long id,
        OperationKind kind,
        long? orderNumber,
        long? benchNumber,
        OperationState state,
        DateTimeOffset startedAt,
        DateTimeOffset? finishedAt,
        string logPath,
        string? logTail,
        string? errorCode,
        string? errorMessage,
        string? recoveryJson) =>
        new(id, kind, orderNumber, benchNumber, state, startedAt, finishedAt, logPath, logTail, errorCode, errorMessage, recoveryJson);

    public void Succeed(DateTimeOffset now, string? logTail)
    {
        State = OperationState.Succeeded;
        FinishedAt = now;
        LogTail = logTail;
        ErrorCode = null;
        ErrorMessage = null;
    }

    public void Fail(string errorCode, string errorMessage, DateTimeOffset now, string? logTail)
    {
        State = OperationState.Failed;
        FinishedAt = now;
        LogTail = logTail;
        ErrorCode = errorCode;
        ErrorMessage = errorMessage;
    }

    public void Interrupt(DateTimeOffset now)
    {
        State = OperationState.Interrupted;
        FinishedAt = now;
    }
}
