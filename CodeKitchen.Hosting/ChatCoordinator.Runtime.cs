using System.Runtime.CompilerServices;
using System.Threading.Channels;
using CodeKitchen.Application.Abstractions.Chat;
using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Contracts.Agents;
using CodeKitchen.Contracts.Common;
using Microsoft.Extensions.Logging;

namespace CodeKitchen.Hosting;

public sealed partial class ChatCoordinator
{
    public async Task<Result<IAsyncDisposable>> AcquireFinishGuardAsync(long orderNumber, CancellationToken ct)
    {
        var orderGate = GetOrderGate(orderNumber);
        await orderGate.WaitAsync(ct);
        try
        {
            ChatSessionRecord[] sessions;
            await using (var uow = await unitOfWorkFactory.BeginAsync(true, ct))
            {
                sessions = (await uow.ChatSessions.ListByOrderAsync(orderNumber, ct)).ToArray();
            }

            for (var index = 0; index < sessions.Length; index++)
            {
                var session = sessions[index];
                if (_sessions.TryGetValue(session.Id, out var attached))
                {
                    sessions[index] = attached.Record;
                    continue;
                }

                var recoveredStatus = session.Status switch
                {
                    ChatSessionStatus.Creating => ChatSessionStatus.Failed,
                    ChatSessionStatus.Working
                        or ChatSessionStatus.NeedsPermission
                        or ChatSessionStatus.NeedsQuestion => ChatSessionStatus.Interrupted,
                    _ => session.Status
                };
                if (recoveredStatus != session.Status)
                {
                    sessions[index] = session with
                    {
                        Status = recoveredStatus,
                        UpdatedAt = clock.UtcNow
                    };
                    await SaveRecordAsync(sessions[index], ct);
                }
            }

            var blocked = sessions.FirstOrDefault(session =>
                session.Status is ChatSessionStatus.Working
                    or ChatSessionStatus.NeedsPermission
                    or ChatSessionStatus.NeedsQuestion);
            if (blocked is not null)
            {
                orderGate.Release();
                return Result<IAsyncDisposable>.Fail(
                    KitchenErrorCode.ChatLifecycleBlocked,
                    $"Chat session '{blocked.Title}' is {blocked.Status}.",
                    hint: "Stop the turn or resolve the pending request before finishing this order.");
            }

            foreach (var preparation in _preparations.Values
                         .Where(preparation => preparation.OrderNumber == orderNumber)
                         .ToArray())
            {
                if (_preparations.TryGetValue(preparation.Id, out var existing))
                {
                    await existing.Runtime.DisposeAsync();
                    _preparations.TryRemove(preparation.Id, out _);
                }
            }

            foreach (var record in sessions)
            {
                if (!_sessions.TryGetValue(record.Id, out var live))
                {
                    continue;
                }

                if (live.Record.Status is ChatSessionStatus.Working
                    or ChatSessionStatus.NeedsPermission
                    or ChatSessionStatus.NeedsQuestion)
                {
                    orderGate.Release();
                    return Result<IAsyncDisposable>.Fail(
                        KitchenErrorCode.ChatLifecycleBlocked,
                        $"Chat session '{live.Record.Title}' is {live.Record.Status}.",
                        hint: "Stop the turn or resolve the pending request before finishing this order.");
                }

                if (live.Record.Capabilities.SessionClose)
                {
                    await live.Runtime.CloseAsync(ct);
                }

                try
                {
                    await live.DisposeAsync();
                }
                catch (Exception ex)
                {
                    logger.LogError(
                        ex,
                        "The agent could not be stopped for chat session {ChatSessionId} on order {OrderNumber}.",
                        live.Record.Id,
                        live.Record.OrderNumber);
                    try
                    {
                        await UpdateRecordAsync(live, current => current with
                        {
                            Status = ChatSessionStatus.Unavailable,
                            UpdatedAt = clock.UtcNow
                        }, CancellationToken.None);
                    }
                    catch (Exception updateException)
                    {
                        logger.LogError(
                            updateException,
                            "Could not mark chat session {ChatSessionId} unavailable after agent shutdown failed.",
                            live.Record.Id);
                    }

                    orderGate.Release();
                    return Result<IAsyncDisposable>.Fail(
                        KitchenErrorCode.ChatLifecycleBlocked,
                        $"The agent for chat session '{live.Record.Title}' could not be stopped.",
                        hint: "Keep the order active until the agent process is confirmed stopped.");
                }

                _sessions.TryRemove(record.Id, out _);
                var closed = record with
                {
                    Status = ChatSessionStatus.Closed,
                    UpdatedAt = clock.UtcNow
                };
                await SaveRecordAsync(closed, ct);
            }

            return Result<IAsyncDisposable>.Ok(new OrderChatGuard(orderGate));
        }
        catch
        {
            if (orderGate.CurrentCount == 0)
            {
                orderGate.Release();
            }

            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        Exception? failure = null;
        foreach (var preparation in _preparations.Values.ToArray())
        {
            if (_preparations.TryGetValue(preparation.Id, out var existing))
            {
                try
                {
                    await existing.Runtime.DisposeAsync();
                    _preparations.TryRemove(preparation.Id, out _);
                }
                catch (Exception ex)
                {
                    logger.LogError(
                        ex,
                        "Prepared agent {PreparationId} for order {OrderNumber} could not be stopped.",
                        existing.Id,
                        existing.OrderNumber);
                    failure ??= ex;
                }
            }
        }

        foreach (var pair in _sessions.ToArray())
        {
            if (!_sessions.TryGetValue(pair.Key, out var live))
            {
                continue;
            }

            if (live.Record.Status is ChatSessionStatus.Working
                or ChatSessionStatus.NeedsPermission
                or ChatSessionStatus.NeedsQuestion)
            {
                try
                {
                    await UpdateRecordAsync(live, current => current with
                    {
                        Status = ChatSessionStatus.Interrupted,
                        UpdatedAt = clock.UtcNow
                    }, CancellationToken.None);
                }
                catch (Exception ex)
                {
                    logger.LogError(
                        ex,
                        "The agent could not be stopped for chat session {ChatSessionId} on order {OrderNumber}.",
                        live.Record.Id,
                        live.Record.OrderNumber);
                    failure ??= ex;
                }
            }

            try
            {
                await live.DisposeAsync();
                _sessions.TryRemove(pair.Key, out _);
            }
            catch (Exception ex)
            {
                failure ??= ex;
            }
        }

        foreach (var subscriber in _orderStatusSubscribers.Values)
        {
            subscriber.Writer.TryComplete();
        }

        _orderStatusSubscribers.Clear();

        if (failure is not null)
        {
            throw new InvalidOperationException("One or more chat runtimes could not be shut down cleanly.", failure);
        }

        _disposed = true;
        foreach (var orderGate in _orderGates.Values)
        {
            orderGate.Dispose();
        }
    }

    private sealed class OrderChatGuard(SemaphoreSlim orderGate) : IAsyncDisposable
    {
        private bool _disposed;

        public ValueTask DisposeAsync()
        {
            if (!_disposed)
            {
                _disposed = true;
                orderGate.Release();
            }

            return ValueTask.CompletedTask;
        }
    }

    private sealed class LiveChatSession(ChatSessionRecord record, IAgentSession runtime) : IAsyncDisposable
    {
        private const int MaxRetainedEvents = 256;
        private readonly SemaphoreSlim _recordGate = new(1, 1);
        private readonly object _eventGate = new();
        private readonly List<ChatEvent> _history = [];
        private readonly HashSet<Channel<ChatEvent>> _subscribers = [];
        private readonly HashSet<string> _pendingPermissions = new(StringComparer.Ordinal);
        private ChatSessionRecord _record = record;
        private bool _disposed;

        public ChatSessionRecord Record => Volatile.Read(ref _record);

        public IAgentSession Runtime { get; } = runtime;

        public CancellationTokenSource PumpCancellation { get; } = new();

        public Task PumpTask { get; set; } = Task.CompletedTask;

        public async Task UpdateRecordAsync(
            IUnitOfWorkFactory unitOfWorkFactory,
            IClock clock,
            Func<ChatSessionRecord, ChatSessionRecord> update,
            CancellationToken ct)
        {
            await _recordGate.WaitAsync(ct);
            try
            {
                await using var uow = await unitOfWorkFactory.BeginAsync(false, ct);
                var current = await uow.ChatSessions.GetAsync(Record.Id, ct)
                    ?? throw new InvalidOperationException("The chat session metadata no longer exists.");
                var updated = update(current) with { UpdatedAt = clock.UtcNow };
                await uow.ChatSessions.UpdateAsync(updated, ct);
                await uow.CommitAsync(ct);
                Volatile.Write(ref _record, updated);
            }
            finally
            {
                _recordGate.Release();
            }
        }

        public void Publish(ChatEvent chatEvent)
        {
            lock (_eventGate)
            {
                _history.Add(chatEvent);
                if (_history.Count > MaxRetainedEvents)
                {
                    _history.RemoveAt(0);
                }

                foreach (var subscriber in _subscribers)
                {
                    subscriber.Writer.TryWrite(chatEvent);
                }
            }
        }

        public void AddPermission(string requestId)
        {
            lock (_eventGate)
            {
                _pendingPermissions.Add(requestId);
            }
        }

        public bool ResolvePermission(string requestId)
        {
            lock (_eventGate)
            {
                _pendingPermissions.Remove(requestId);
                return _pendingPermissions.Count > 0;
            }
        }

        public void ClearPermissions()
        {
            lock (_eventGate)
            {
                _pendingPermissions.Clear();
            }
        }

        public async IAsyncEnumerable<ChatEvent> SubscribeAsync(
            [EnumeratorCancellation] CancellationToken ct)
        {
            var channel = Channel.CreateBounded<ChatEvent>(
                new BoundedChannelOptions(MaxRetainedEvents)
                {
                    FullMode = BoundedChannelFullMode.DropOldest,
                    SingleReader = true,
                    SingleWriter = false
                });
            lock (_eventGate)
            {
                foreach (var chatEvent in _history)
                {
                    channel.Writer.TryWrite(chatEvent);
                }

                _subscribers.Add(channel);
            }

            try
            {
                await foreach (var chatEvent in channel.Reader.ReadAllAsync(ct))
                {
                    yield return chatEvent;
                }
            }
            finally
            {
                lock (_eventGate)
                {
                    _subscribers.Remove(channel);
                    channel.Writer.TryComplete();
                }
            }
        }

        public async ValueTask DisposeAsync()
        {
            if (_disposed)
            {
                return;
            }

            PumpCancellation.Cancel();
            Exception? pumpFailure = null;
            try
            {
                await PumpTask;
            }
            catch (Exception ex)
            {
                pumpFailure = ex;
            }

            await Runtime.DisposeAsync();
            _disposed = true;
            PumpCancellation.Dispose();
            _recordGate.Dispose();
            lock (_eventGate)
            {
                foreach (var subscriber in _subscribers)
                {
                    subscriber.Writer.TryComplete();
                }

                _subscribers.Clear();
            }

            if (pumpFailure is not null)
            {
                throw new InvalidOperationException("The chat event pump did not stop cleanly.", pumpFailure);
            }
        }
    }
}
