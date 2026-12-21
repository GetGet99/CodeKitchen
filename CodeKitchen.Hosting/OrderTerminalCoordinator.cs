using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Application.Abstractions.Terminal;
using CodeKitchen.Application.UseCases.Orders;
using CodeKitchen.Contracts.Api;
using CodeKitchen.Contracts.Benches;
using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Orders;
using CodeKitchen.Contracts.Terminals;
using Microsoft.Extensions.Logging;

namespace CodeKitchen.Hosting;

public sealed class OrderTerminalCoordinator(
    StartTerminalHandler startTerminal,
    SavePastedTerminalImageHandler savePastedImage,
    OrderDetailsQuery orderDetails,
    IClock clock,
    ILogger<OrderTerminalCoordinator> logger)
    : IOrderTerminalApi, IOrderTerminalLifecycleGuard, IAsyncDisposable
{
    private readonly ConcurrentDictionary<string, LiveTerminalSession> _sessions = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<long, SemaphoreSlim> _orderGates = new();
    private readonly ConcurrentDictionary<long, int> _titleNumbers = new();
    private volatile bool _shuttingDown;
    private volatile bool _disposed;

    public Task<Result<IReadOnlyList<TerminalSessionSummary>>> ListAllSessionsAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        IReadOnlyList<TerminalSessionSummary> sessions = _sessions.Values
            .OrderBy(session => session.OrderNumber)
            .ThenBy(session => session.StartedAt)
            .Select(session => session.ToSummary())
            .ToArray();
        return Task.FromResult(Result<IReadOnlyList<TerminalSessionSummary>>.Ok(sessions));
    }

    public async Task<Result> StopAllAsync(CancellationToken ct)
    {
        if (_disposed)
        {
            return Result.Ok();
        }

        _shuttingDown = true;
        var gates = _orderGates.Values.ToArray();
        var acquired = new List<SemaphoreSlim>(gates.Length);
        try
        {
            foreach (var gate in gates)
            {
                await gate.WaitAsync(ct);
                acquired.Add(gate);
            }

            KitchenError? failure = null;
            foreach (var session in _sessions.Values.ToArray())
            {
                var stopped = await session.StopAsync();
                if (!stopped.IsSuccess)
                {
                    failure ??= stopped.Error;
                }
            }

            if (failure is not null)
            {
                _shuttingDown = false;
                return Result.Fail(failure);
            }

            return Result.Ok();
        }
        catch
        {
            _shuttingDown = false;
            throw;
        }
        finally
        {
            for (var index = acquired.Count - 1; index >= 0; index--)
            {
                acquired[index].Release();
            }
        }
    }

    public Task<Result> ResumeAfterShutdownFailureAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (_sessions.Count > 0 && _disposed)
        {
            return Task.FromResult(Result.Fail(
                KitchenErrorCode.TerminalShutdownFailed,
                "The terminal runtime could not be restored after shutdown."));
        }

        _disposed = false;
        _shuttingDown = false;
        return Task.FromResult(Result.Ok());
    }

    public async Task<Result<IReadOnlyList<TerminalSessionSummary>>> ListSessionsAsync(
        long orderNumber,
        CancellationToken ct)
    {
        var gate = GetOrderGate(orderNumber);
        await gate.WaitAsync(ct);
        try
        {
            var orderResult = await orderDetails.ExecuteAsync(orderNumber, ct);
            if (!orderResult.IsSuccess)
            {
                return Result<IReadOnlyList<TerminalSessionSummary>>.Fail(orderResult.Error!);
            }

            if (!HasActiveBench(orderResult.Value!))
            {
                return Result<IReadOnlyList<TerminalSessionSummary>>.Ok([]);
            }

            IReadOnlyList<TerminalSessionSummary> result = _sessions.Values
                .Where(session => session.OrderNumber == orderNumber)
                .OrderBy(session => session.StartedAt)
                .Select(session => session.ToSummary())
                .ToArray();
            return Result<IReadOnlyList<TerminalSessionSummary>>.Ok(result);
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task<Result<ITerminalSessionConnection>> StartAsync(
        long orderNumber,
        TerminalSize initialSize,
        CancellationToken ct)
    {
        if (_shuttingDown || _disposed)
        {
            return Result<ITerminalSessionConnection>.Fail(
                KitchenErrorCode.TerminalStartupFailed,
                "The kitchen terminal runtime is shutting down.");
        }

        var gate = GetOrderGate(orderNumber);
        await gate.WaitAsync(ct);
        try
        {
            if (_shuttingDown || _disposed)
            {
                return Result<ITerminalSessionConnection>.Fail(
                    KitchenErrorCode.TerminalStartupFailed,
                    "The kitchen terminal runtime is shutting down.");
            }

            var process = await startTerminal.ExecuteAsync(orderNumber, initialSize, ct);
            if (!process.IsSuccess)
            {
                return Result<ITerminalSessionConnection>.Fail(process.Error!);
            }

            var number = _titleNumbers.AddOrUpdate(orderNumber, 1, static (_, current) => current + 1);
            var session = new LiveTerminalSession(
                Guid.NewGuid().ToString("N"),
                orderNumber,
                $"Terminal {number}",
                clock.UtcNow,
                process.Value!,
                logger);
            if (!_sessions.TryAdd(session.Id, session))
            {
                await session.DisposeAsync();
                return Result<ITerminalSessionConnection>.Fail(
                    KitchenErrorCode.TerminalStartupFailed,
                    "The terminal session could not be registered.");
            }

            return Result<ITerminalSessionConnection>.Ok(session);
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task<Result<ITerminalSessionConnection>> ConnectAsync(
        long orderNumber,
        string sessionId,
        CancellationToken ct)
    {
        if (_shuttingDown || _disposed)
        {
            return Result<ITerminalSessionConnection>.Fail(
                KitchenErrorCode.TerminalStartupFailed,
                "The kitchen terminal runtime is shutting down.");
        }

        if (!_sessions.TryGetValue(sessionId, out var session) || session.OrderNumber != orderNumber)
        {
            return Result<ITerminalSessionConnection>.Fail(
                KitchenErrorCode.TerminalSessionNotFound,
                "This terminal session is no longer available.");
        }

        var gate = GetOrderGate(orderNumber);
        await gate.WaitAsync(ct);
        try
        {
            if (_shuttingDown || _disposed)
            {
                return Result<ITerminalSessionConnection>.Fail(
                    KitchenErrorCode.TerminalStartupFailed,
                    "The kitchen terminal runtime is shutting down.");
            }

            var orderResult = await orderDetails.ExecuteAsync(session.OrderNumber, ct);
            if (!orderResult.IsSuccess)
            {
                return Result<ITerminalSessionConnection>.Fail(orderResult.Error!);
            }

            if (!HasActiveBench(orderResult.Value!))
            {
                return Result<ITerminalSessionConnection>.Fail(
                    KitchenErrorCode.InvalidOrderState,
                    $"Order #{orderNumber:D3} must be active with its occupied bench to open a terminal.");
            }

            return Result<ITerminalSessionConnection>.Ok(session);
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task<Result<string>> SavePastedImageAsync(ReadOnlyMemory<byte> pngBytes, CancellationToken ct)
    {
        if (_shuttingDown || _disposed)
        {
            return Result<string>.Fail(
                KitchenErrorCode.TerminalImagePasteFailed,
                "The kitchen terminal runtime is shutting down.");
        }

        return await savePastedImage.ExecuteAsync(pngBytes, ct);
    }

    public async Task<Result<IAsyncDisposable>> AcquireFinishGuardAsync(long orderNumber, CancellationToken ct)
    {
        var gate = GetOrderGate(orderNumber);
        await gate.WaitAsync(ct);
        try
        {
            foreach (var session in _sessions.Values.Where(item => item.OrderNumber == orderNumber).ToArray())
            {
                var stopped = await session.StopAsync();
                if (!stopped.IsSuccess)
                {
                    gate.Release();
                    return Result<IAsyncDisposable>.Fail(stopped.Error!);
                }
            }

            return Result<IAsyncDisposable>.Ok(new OrderTerminalGuard(gate));
        }
        catch
        {
            gate.Release();
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        var stopped = await StopAllAsync(CancellationToken.None);
        if (!stopped.IsSuccess)
        {
            throw new InvalidOperationException(stopped.Error!.Message);
        }

        Exception? failure = null;
        foreach (var session in _sessions.Values.ToArray())
        {
            try
            {
                await session.DisposeAsync();
                _sessions.TryRemove(session.Id, out _);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Terminal session {TerminalSessionId} could not be disposed.", session.Id);
                failure ??= ex;
            }
        }

        if (failure is not null)
        {
            throw new InvalidOperationException("One or more terminal sessions could not be shut down.", failure);
        }

        _disposed = true;
    }

    private SemaphoreSlim GetOrderGate(long orderNumber) =>
        _orderGates.GetOrAdd(orderNumber, static _ => new SemaphoreSlim(1, 1));

    private static bool HasActiveBench(OrderDetail order) =>
        order.Status == OrderStatus.Active
        && order.Bench is { State: BenchState.Occupied } bench
        && bench.OrderNumber == order.Number;

    private sealed class OrderTerminalGuard(SemaphoreSlim gate) : IAsyncDisposable
    {
        private bool _disposed;

        public ValueTask DisposeAsync()
        {
            if (!_disposed)
            {
                _disposed = true;
                gate.Release();
            }

            return ValueTask.CompletedTask;
        }
    }

    private sealed class LiveTerminalSession : ITerminalSessionConnection, IAsyncDisposable
    {
        private readonly ITerminalProcessSession _process;
        private readonly ILogger _logger;
        private readonly Channel<ReadOnlyMemory<byte>> _output = Channel.CreateBounded<ReadOnlyMemory<byte>>(
            new BoundedChannelOptions(128)
            {
                FullMode = BoundedChannelFullMode.Wait,
                SingleReader = true,
                SingleWriter = true
            });
        private readonly CancellationTokenSource _outputCts = new();
        private readonly Task _outputPump;
        private volatile TerminalSessionState _state = TerminalSessionState.Running;
        private int? _exitCode;
        private string? _errorMessage;
        private volatile bool _disposed;

        public LiveTerminalSession(
            string id,
            long orderNumber,
            string title,
            DateTimeOffset startedAt,
            ITerminalProcessSession process,
            ILogger logger)
        {
            Id = id;
            OrderNumber = orderNumber;
            Title = title;
            StartedAt = startedAt;
            _process = process;
            _logger = logger;
            _outputPump = PumpOutputAsync();
        }

        public string Id { get; }

        public long OrderNumber { get; }

        public string Title { get; }

        public DateTimeOffset StartedAt { get; }

        public TerminalSessionState State => _state;

        public int? ExitCode => _exitCode;

        public async IAsyncEnumerable<ReadOnlyMemory<byte>> ReadOutputAsync(
            [EnumeratorCancellation] CancellationToken ct)
        {
            await foreach (var chunk in _output.Reader.ReadAllAsync(ct).ConfigureAwait(false))
            {
                yield return chunk;
            }
        }

        public bool TryWrite(ReadOnlyMemory<byte> data) =>
            !_disposed && State == TerminalSessionState.Running && _process.TryWrite(data);

        public void Resize(TerminalSize size)
        {
            if (State == TerminalSessionState.Running)
            {
                _process.Resize(size);
            }
        }

        public async Task<Result> StopAsync()
        {
            if (State == TerminalSessionState.Exited)
            {
                return Result.Ok();
            }

            try
            {
                _state = TerminalSessionState.Running;
                await _process.StopAsync().ConfigureAwait(false);
                _exitCode = _process.ExitCode;
                _state = TerminalSessionState.Exited;
                return Result.Ok();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Terminal session {TerminalSessionId} on order {OrderNumber} could not be stopped.",
                    Id, OrderNumber);
                _errorMessage = ex.Message;
                _state = TerminalSessionState.Failed;
                return Result.Fail(
                    KitchenErrorCode.TerminalShutdownFailed,
                    "The terminal process could not be confirmed stopped.",
                    ex.Message,
                    "Keep the order active and retry after checking the terminal process.");
            }
        }

        public TerminalSessionSummary ToSummary() =>
            new(Id, OrderNumber, Title, State, StartedAt, ExitCode, _errorMessage);

        public async ValueTask DisposeAsync()
        {
            if (_disposed)
            {
                return;
            }

            if (State == TerminalSessionState.Running)
            {
                var stopped = await StopAsync();
                if (!stopped.IsSuccess)
                {
                    throw new InvalidOperationException(stopped.Error!.Message);
                }
            }

            _disposed = true;
            _outputCts.Cancel();
            await _process.DisposeAsync().ConfigureAwait(false);
            await _outputPump.ConfigureAwait(false);
            _outputCts.Dispose();
        }

        private async Task PumpOutputAsync()
        {
            try
            {
                await foreach (var chunk in _process.ReadOutputAsync(_outputCts.Token).ConfigureAwait(false))
                {
                    await _output.Writer.WriteAsync(chunk, _outputCts.Token).ConfigureAwait(false);
                }

                if (State == TerminalSessionState.Running && !_process.IsRunning)
                {
                    _exitCode = _process.ExitCode;
                    _state = TerminalSessionState.Exited;
                }
            }
            catch (OperationCanceledException) when (_outputCts.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Terminal output for session {TerminalSessionId} failed.", Id);
                _errorMessage = ex.Message;
                _state = TerminalSessionState.Failed;
            }
            finally
            {
                _output.Writer.TryComplete();
            }
        }
    }
}
