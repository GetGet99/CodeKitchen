using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Terminals;

namespace CodeKitchen.Contracts.Api;

public interface IOrderTerminalApi
{
    Task<Result<IReadOnlyList<TerminalSessionSummary>>> ListAllSessionsAsync(CancellationToken ct);

    Task<Result> StopAllAsync(CancellationToken ct);

    Task<Result> ResumeAfterShutdownFailureAsync(CancellationToken ct);

    Task<Result<IReadOnlyList<TerminalSessionSummary>>> ListSessionsAsync(long orderNumber, CancellationToken ct);

    Task<Result<ITerminalSessionConnection>> StartAsync(long orderNumber, TerminalSize initialSize, CancellationToken ct);

    Task<Result<ITerminalSessionConnection>> ConnectAsync(
        long orderNumber,
        string sessionId,
        CancellationToken ct);

    Task<Result<string>> SavePastedImageAsync(ReadOnlyMemory<byte> pngBytes, CancellationToken ct);
}
