using CodeKitchen.Contracts.Terminals;
using UnoTerminal.Contracts;
using TerminalGridSize = UnoTerminal.Contracts.TerminalSize;

namespace CodeKitchen.FE.Features.Terminals;

public sealed class OrderTerminalTransport(ILogger<OrderTerminalTransport> logger)
    : ITerminalTransport, IAsyncDisposable
{
    private readonly object _gate = new();
    private CancellationTokenSource? _outputCts;
    private ITerminalSessionConnection? _connection;
    private Task? _outputTask;
    private Action<ReadOnlyMemory<byte>>? _outputReceived;
    private TaskCompletionSource _outputSubscriberReady = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private TerminalGridSize _lastSize = TerminalGridSize.Default;
    private bool _disposed;

    public event Action<ReadOnlyMemory<byte>>? OutputReceived
    {
        add
        {
            lock (_gate)
            {
                _outputReceived += value;
                _outputSubscriberReady.TrySetResult();
            }
        }
        remove
        {
            lock (_gate)
            {
                _outputReceived -= value;
                if (_outputReceived is null)
                {
                    _outputSubscriberReady = new TaskCompletionSource(
                        TaskCreationOptions.RunContinuationsAsynchronously);
                }
            }
        }
    }

    public event Action? Closed;

    public TerminalGridSize LastSize
    {
        get
        {
            lock (_gate)
            {
                return _lastSize;
            }
        }
    }

    public void Write(ReadOnlySpan<byte> data)
    {
        ITerminalSessionConnection? connection;
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            connection = _connection;
        }

        if (connection is not null && !connection.TryWrite(data.ToArray()))
        {
            logger.LogWarning("Terminal input was rejected for session {TerminalSessionId}.", connection.Id);
        }
    }

    public void Resize(TerminalGridSize size)
    {
        ITerminalSessionConnection? connection;
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _lastSize = size;
            connection = _connection;
        }

        connection?.Resize(new CodeKitchen.Contracts.Terminals.TerminalSize(size.Cols, size.Rows));
    }

    public void Attach(ITerminalSessionConnection connection)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_connection is not null)
            {
                throw new InvalidOperationException("A terminal connection is already attached.");
            }

            _connection = connection;
            _outputCts = new CancellationTokenSource();
            _outputTask = PumpOutputAsync(connection, _outputCts.Token);
        }

        connection.Resize(new CodeKitchen.Contracts.Terminals.TerminalSize(LastSize.Cols, LastSize.Rows));
    }

    public async ValueTask DisposeAsync()
    {
        Task? outputTask;
        CancellationTokenSource? outputCts;
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            outputCts = _outputCts;
            outputTask = _outputTask;
        }

        outputCts?.Cancel();
        if (outputTask is not null)
        {
            await outputTask.ConfigureAwait(false);
        }

        outputCts?.Dispose();
    }

    private async Task PumpOutputAsync(ITerminalSessionConnection connection, CancellationToken ct)
    {
        try
        {
            await foreach (var chunk in connection.ReadOutputAsync(ct).ConfigureAwait(false))
            {
                while (true)
                {
                    Action<ReadOnlyMemory<byte>>? outputReceived;
                    Task waitForSubscriber;
                    lock (_gate)
                    {
                        outputReceived = _outputReceived;
                        waitForSubscriber = _outputSubscriberReady.Task;
                    }

                    if (outputReceived is not null)
                    {
                        outputReceived(chunk);
                        break;
                    }

                    await waitForSubscriber.WaitAsync(ct).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Terminal output failed for session {TerminalSessionId}.", connection.Id);
        }
        finally
        {
            Closed?.Invoke();
        }
    }
}
