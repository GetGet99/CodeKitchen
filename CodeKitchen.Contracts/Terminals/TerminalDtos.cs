using CodeKitchen.Contracts.Common;

namespace CodeKitchen.Contracts.Terminals;

public readonly record struct TerminalSize(int Columns, int Rows);

public enum TerminalSessionState
{
    Starting,
    Running,
    Exited,
    Failed
}

public sealed record TerminalSessionSummary(
    string Id,
    long OrderNumber,
    string Title,
    TerminalSessionState State,
    DateTimeOffset StartedAt,
    int? ExitCode,
    string? ErrorMessage);

public interface ITerminalSessionConnection
{
    string Id { get; }

    long OrderNumber { get; }

    TerminalSessionState State { get; }

    int? ExitCode { get; }

    IAsyncEnumerable<ReadOnlyMemory<byte>> ReadOutputAsync(CancellationToken ct);

    bool TryWrite(ReadOnlyMemory<byte> data);

    void Resize(TerminalSize size);

    Task<Result> StopAsync();
}
