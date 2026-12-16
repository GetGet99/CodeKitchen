using CodeKitchen.Contracts.Kitchens;

namespace CodeKitchen.Application.Abstractions.Platform;

public sealed record ProcessRequest(
    string FileName,
    IReadOnlyList<string> Arguments,
    string? WorkingDirectory,
    IReadOnlyDictionary<string, string>? EnvironmentVariables,
    Action<string>? OnStandardOutput,
    Action<string>? OnStandardError);

public sealed record ProcessResult(int ExitCode, string StandardOutput, string StandardError);

public sealed record ProcessStartRequest(
    string FileName,
    IReadOnlyList<string> Arguments,
    string? WorkingDirectory);

public interface IProcessRunner
{
    Task<ProcessResult> RunAsync(ProcessRequest request, CancellationToken ct);
}

public sealed record PersistentProcessRequest(
    string FileName,
    IReadOnlyList<string> Arguments,
    string? WorkingDirectory);

public interface IPersistentProcessRunner
{
    Task<IPersistentProcess> StartAsync(PersistentProcessRequest request, CancellationToken ct);
}

public interface IPersistentProcess : IAsyncDisposable
{
    bool HasExited { get; }

    IAsyncEnumerable<string> ReadStandardOutputAsync(CancellationToken ct);

    Task WriteStandardInputLineAsync(string line, CancellationToken ct);

    Task<string> ReadStandardErrorTailAsync();

    Task TerminateAsync();
}

public interface IProcessStarter
{
    void Start(ProcessStartRequest request);
}

public interface IShellRunner
{
    Task<ProcessResult> RunAsync(
        string script,
        string workingDirectory,
        IReadOnlyDictionary<string, string> environmentVariables,
        Action<string>? onStandardOutput,
        Action<string>? onStandardError,
        CancellationToken ct);
}

public interface IFileSystem
{
    bool FileExists(string path);

    bool DirectoryExists(string path);

    void CreateDirectory(string path);

    void DeleteDirectory(string path, bool recursive);

    void MoveFile(string source, string destination);

    string CanonicalizePath(string path);

    string GetFullPath(string path);

    bool IsPathUnder(string path, string root);
}

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

public interface IKitchenPathLayout
{
    string HomeDirectory { get; }

    string GlobalDatabasePath { get; }

    string KitchenDirectory(long kitchenId);

    string KitchenDatabasePath(long kitchenId);

    string LockPath(long kitchenId);

    string ActivationEndpointPath(long kitchenId);

    string LogRoot(long kitchenId);

    string OperationLogPath(long kitchenId, long operationId);

    string DefaultBenchRoot(long kitchenId);

    string BenchRoot(long kitchenId, string? benchRootOverride);

    string BenchPath(long kitchenId, long benchNumber, string? benchRootOverride);
}

public sealed record KitchenInstanceAcquisition(
    KitchenInstanceStatus Status,
    IKitchenInstanceLease? Lease,
    Contracts.Common.KitchenError? Error);

public enum KitchenInstanceStatus
{
    Acquired,
    ActivatedExisting,
    Failed
}

public interface IKitchenInstanceCoordinator
{
    Task<KitchenInstanceAcquisition> AcquireAsync(long kitchenId, CancellationToken ct);
}

public interface IKitchenInstanceLease : IAsyncDisposable
{
    long KitchenId { get; }

    IAsyncEnumerable<KitchenActivationRequest> ReadActivationRequestsAsync(CancellationToken ct);
}

public interface IWorkspaceLauncher
{
    Task<Contracts.Common.Result> OpenAsync(string path, Contracts.Api.WorkspaceTarget target, CancellationToken ct);
}

public interface IOperationLogStore
{
    Task AppendAsync(string logPath, string line, CancellationToken ct);

    Task<string?> ReadTailAsync(string logPath, int maxBytes, CancellationToken ct);
}

public interface IGitMutationGate
{
    Task<IDisposable> EnterAsync(CancellationToken ct);
}
