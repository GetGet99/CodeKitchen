using CodeKitchen.Contracts.Terminals;

namespace CodeKitchen.Application.Abstractions.Terminal;

public interface ITerminalProcessHost
{
    Task<ITerminalProcessSession> StartAsync(string workingDirectory, TerminalSize initialSize, CancellationToken ct);
}

public interface ITerminalProcessSession : IAsyncDisposable
{
    bool IsRunning { get; }

    int? ExitCode { get; }

    IAsyncEnumerable<ReadOnlyMemory<byte>> ReadOutputAsync(CancellationToken ct);

    bool TryWrite(ReadOnlyMemory<byte> data);

    void Resize(TerminalSize size);

    Task StopAsync();
}
