using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using CodeKitchen.Application.Abstractions.Chat;
using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Application.Mapping;
using CodeKitchen.Application.UseCases.Chat;
using CodeKitchen.Contracts.Agents;
using CodeKitchen.Contracts.Api;
using CodeKitchen.Contracts.Benches;
using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Orders;
using Microsoft.Extensions.Logging;

namespace CodeKitchen.Hosting;

public sealed partial class ChatCoordinator(
    IUnitOfWorkFactory unitOfWorkFactory,
    IAgentProfilesApi agentProfiles,
    IAgentProvider agentProvider,
    IClock clock,
    IFileSystem fileSystem,
    ChatSessionQueries sessionQueries,
    ILogger<ChatCoordinator> logger)
    : IChatApi, IOrderChatLifecycleGuard, IAsyncDisposable
{
    private readonly ConcurrentDictionary<string, PreparedChatSession> _preparations = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, LiveChatSession> _sessions = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<long, SemaphoreSlim> _orderGates = new();
    private readonly ConcurrentDictionary<Guid, Channel<ChatOrderStatusChanged>> _orderStatusSubscribers = new();
    private bool _disposed;

    public async Task<Result<IReadOnlyList<ChatSessionSummary>>> ListSessionsAsync(
        long orderNumber,
        CancellationToken ct)
    {
        var orderGate = GetOrderGate(orderNumber);
        await orderGate.WaitAsync(ct);
        try
        {
            var result = await sessionQueries.ListAsync(orderNumber, ct);
            if (!result.IsSuccess)
            {
                return result;
            }

            var hasStaleSessions = false;
            foreach (var session in result.Value!)
            {
                if (_sessions.ContainsKey(session.Id))
                {
                    continue;
                }

                var status = session.Status switch
                {
                    ChatSessionStatus.Creating => ChatSessionStatus.Failed,
                    ChatSessionStatus.Working
                        or ChatSessionStatus.NeedsPermission
                        or ChatSessionStatus.NeedsQuestion => ChatSessionStatus.Interrupted,
                    _ => session.Status
                };
                if (status == session.Status)
                {
                    continue;
                }

                var record = await ReadRecordAsync(session.Id, ct);
                if (!record.IsSuccess)
                {
                    continue;
                }

                await SaveRecordAsync(record.Value! with
                {
                    Status = status,
                    UpdatedAt = clock.UtcNow
                }, ct);
                hasStaleSessions = true;
            }

            return hasStaleSessions
                ? await sessionQueries.ListAsync(orderNumber, ct)
                : result;
        }
        finally
        {
            orderGate.Release();
        }
    }

    public Task<Result<ChatSessionSummary>> GetSessionAsync(string sessionId, CancellationToken ct) =>
        sessionQueries.GetAsync(sessionId, ct);

    public async IAsyncEnumerable<ChatOrderStatusChanged> SubscribeOrderStatusAsync(
        [EnumeratorCancellation] CancellationToken ct)
    {
        var id = Guid.NewGuid();
        var channel = Channel.CreateBounded<ChatOrderStatusChanged>(
            new BoundedChannelOptions(64)
            {
                FullMode = BoundedChannelFullMode.DropOldest,
                SingleReader = true,
                SingleWriter = false
            });
        _orderStatusSubscribers[id] = channel;
        try
        {
            await foreach (var update in channel.Reader.ReadAllAsync(ct))
            {
                yield return update;
            }
        }
        finally
        {
            _orderStatusSubscribers.TryRemove(id, out _);
            channel.Writer.TryComplete();
        }
    }

    public async Task<Result<ChatSessionPreparation>> PrepareSessionAsync(
        CreateChatSessionRequest request,
        CancellationToken ct)
    {
        var orderGate = GetOrderGate(request.OrderNumber);
        await orderGate.WaitAsync(ct);
        try
        {
            var workspace = await GetActiveWorkspaceAsync(request.OrderNumber, ct);
            if (!workspace.IsSuccess)
            {
                return Result<ChatSessionPreparation>.Fail(workspace.Error!);
            }

            var profileResult = await FindProfileAsync(request.AgentProfileId, ct);
            if (!profileResult.IsSuccess)
            {
                return Result<ChatSessionPreparation>.Fail(profileResult.Error!);
            }

            var prepared = await agentProvider.PrepareAsync(profileResult.Value!, workspace.Value!.Path, ct);
            if (!prepared.IsSuccess)
            {
                return Result<ChatSessionPreparation>.Fail(prepared.Error!);
            }

            var capabilities = prepared.Value!.Capabilities;
            var restoreWarning = capabilities.SessionHistoryReplay
                ? null
                : capabilities.SessionResume
                    ? "This agent can resume its context, but cannot replay earlier messages. CodeKitchen does not store transcripts. Continue?"
                    : "This agent cannot restore this session after its connection closes. CodeKitchen does not store transcripts. Continue?";
            var preparationId = Guid.NewGuid().ToString("N");
            var preparation = new PreparedChatSession(
                preparationId,
                request.OrderNumber,
                profileResult.Value!,
                prepared.Value!,
                restoreWarning);
            if (!_preparations.TryAdd(preparationId, preparation))
            {
                await preparation.Runtime.DisposeAsync();
                return Result<ChatSessionPreparation>.Fail(
                    KitchenErrorCode.AgentStartupFailed,
                    "The agent preparation could not be retained.");
            }

            return Result<ChatSessionPreparation>.Ok(
                new ChatSessionPreparation(preparationId, capabilities, restoreWarning));
        }
        finally
        {
            orderGate.Release();
        }
    }

    public async Task<Result<ChatSessionSummary>> CreateSessionAsync(
        string preparationId,
        bool acceptRestoreWarning,
        CancellationToken ct)
    {
        if (!_preparations.TryGetValue(preparationId, out var preparation))
        {
            return Result<ChatSessionSummary>.Fail(
                KitchenErrorCode.AgentStartupFailed,
                "The session preparation is no longer available. Prepare a new session and retry.");
        }

        if (preparation.RestoreWarning is not null && !acceptRestoreWarning)
        {
            await CancelPreparationAsync(preparationId, CancellationToken.None);
            return Result<ChatSessionSummary>.Fail(
                KitchenErrorCode.ChatSessionUnavailable,
                "Session creation was cancelled because history cannot be restored.");
        }

        var orderGate = GetOrderGate(preparation.OrderNumber);
        var enteredOrderGate = false;
        var consumedPreparation = false;
        ChatSessionRecord? createdRecord = null;
        IAgentSession? createdRuntime = null;
        try
        {
            await orderGate.WaitAsync(ct);
            enteredOrderGate = true;
            if (!_preparations.TryRemove(preparationId, out preparation))
            {
                return Result<ChatSessionSummary>.Fail(
                    KitchenErrorCode.AgentStartupFailed,
                    "The session preparation is no longer available. Prepare a new session and retry.");
            }

            consumedPreparation = true;
            var workspace = await GetActiveWorkspaceAsync(preparation.OrderNumber, ct);
            if (!workspace.IsSuccess)
            {
                await preparation.Runtime.DisposeAsync();
                return Result<ChatSessionSummary>.Fail(workspace.Error!);
            }

            var now = clock.UtcNow;
            var record = new ChatSessionRecord(
                Guid.NewGuid().ToString("N"),
                preparation.OrderNumber,
                preparation.Profile.Id,
                preparation.Profile.DisplayName,
                null,
                "New chat",
                ChatSessionStatus.Creating,
                false,
                preparation.Runtime.Capabilities,
                now,
                now);
            createdRecord = record;
            await using (var uow = await unitOfWorkFactory.BeginAsync(false, ct))
            {
                await uow.ChatSessions.InsertAsync(record, ct);
                await uow.CommitAsync(ct);
            }

            var created = await preparation.Runtime.CreateSessionAsync(workspace.Value!.Path, ct);
            if (!created.IsSuccess)
            {
                await preparation.Runtime.DisposeAsync();
                await MarkCreationFailedAsync(record, CancellationToken.None);
                return Result<ChatSessionSummary>.Fail(created.Error!);
            }

            createdRuntime = created.Value!;
            record = record with
            {
                ExternalSessionId = created.Value!.ExternalSessionId,
                Status = ChatSessionStatus.Idle,
                Capabilities = created.Value.Capabilities,
                UpdatedAt = clock.UtcNow
            };
            await SaveRecordAsync(record, ct);
            var live = new LiveChatSession(record, created.Value);
            createdRuntime = null;
            _sessions[record.Id] = live;
            live.Publish(new ChatSessionChanged(
                record.Id,
                clock.UtcNow,
                record.Title,
                record.Capabilities,
                record.Status,
                created.Value.ConfigurationOptions));
            live.PumpTask = PumpEventsAsync(live, live.PumpCancellation.Token);
            return Result<ChatSessionSummary>.Ok(ChatSessionMapping.ToSummary(record));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            if (consumedPreparation && createdRuntime is not null)
            {
                await createdRuntime.DisposeAsync();
            }

            if (consumedPreparation)
            {
                await preparation!.Runtime.DisposeAsync();
                if (createdRecord is not null)
                {
                    await MarkCreationFailedAsync(createdRecord, CancellationToken.None);
                }
            }

            return Result<ChatSessionSummary>.Fail(
                KitchenErrorCode.AgentStartupFailed,
                "Session creation was cancelled.");
        }
        catch
        {
            if (consumedPreparation && createdRuntime is not null)
            {
                await createdRuntime.DisposeAsync();
            }

            if (consumedPreparation)
            {
                await preparation!.Runtime.DisposeAsync();
                if (createdRecord is not null)
                {
                    await MarkCreationFailedAsync(createdRecord, CancellationToken.None);
                }
            }

            throw;
        }
        finally
        {
            if (enteredOrderGate)
            {
                orderGate.Release();
            }
        }
    }

    public async Task<Result> CancelPreparationAsync(string preparationId, CancellationToken ct)
    {
        if (!_preparations.TryGetValue(preparationId, out var preparation))
        {
            return Result.Fail(
                KitchenErrorCode.AgentStartupFailed,
                "The session preparation is no longer available.");
        }

        var orderGate = GetOrderGate(preparation.OrderNumber);
        await orderGate.WaitAsync(ct);
        try
        {
            if (!_preparations.TryGetValue(preparationId, out preparation))
            {
                return Result.Fail(
                    KitchenErrorCode.AgentStartupFailed,
                    "The session preparation is no longer available.");
            }

            await preparation.Runtime.DisposeAsync();
            _preparations.TryRemove(preparationId, out _);
            return Result.Ok();
        }
        finally
        {
            orderGate.Release();
        }
    }

    public async IAsyncEnumerable<ChatEvent> SubscribeAsync(
        string sessionId,
        [EnumeratorCancellation] CancellationToken ct)
    {
        if (_sessions.TryGetValue(sessionId, out var session))
        {
            await foreach (var chatEvent in session.SubscribeAsync(ct))
            {
                yield return chatEvent;
            }
        }
    }

    public async Task<Result<IReadOnlyList<ChatConfigurationOption>>> OpenSessionAsync(
        string sessionId,
        CancellationToken ct)
    {
        var recordResult = await ReadRecordAsync(sessionId, ct);
        if (!recordResult.IsSuccess)
        {
            return Result<IReadOnlyList<ChatConfigurationOption>>.Fail(recordResult.Error!);
        }

        var record = recordResult.Value!;
        if (_sessions.TryGetValue(sessionId, out var attached)
            && attached.Record.Status is not (ChatSessionStatus.Unavailable or ChatSessionStatus.Interrupted))
        {
            return Result<IReadOnlyList<ChatConfigurationOption>>.Ok(attached.Runtime.ConfigurationOptions);
        }

        if (string.IsNullOrWhiteSpace(record.ExternalSessionId))
        {
            return Result<IReadOnlyList<ChatConfigurationOption>>.Fail(
                KitchenErrorCode.ChatSessionUnavailable,
                "This chat session has no external agent session to restore.",
                hint: "Start a new chat session.");
        }

        var orderGate = GetOrderGate(record.OrderNumber);
        await orderGate.WaitAsync(ct);
        try
        {
            if (_sessions.TryGetValue(sessionId, out attached))
            {
                if (attached.Record.Status is not (ChatSessionStatus.Unavailable or ChatSessionStatus.Interrupted))
                {
                    return Result<IReadOnlyList<ChatConfigurationOption>>.Ok(attached.Runtime.ConfigurationOptions);
                }

                await attached.DisposeAsync();
                _sessions.TryRemove(sessionId, out _);
            }

            var workspace = await GetActiveWorkspaceAsync(record.OrderNumber, ct);
            if (!workspace.IsSuccess)
            {
                return Result<IReadOnlyList<ChatConfigurationOption>>.Fail(workspace.Error!);
            }

            var profile = await FindProfileAsync(record.AgentProfileId, ct);
            if (!profile.IsSuccess)
            {
                await MarkUnavailableAsync(record, ct);
                return Result<IReadOnlyList<ChatConfigurationOption>>.Fail(
                    KitchenErrorCode.AgentProfileNotFound,
                    $"Agent profile '{record.AgentProfileName}' is no longer configured.",
                    hint: "Restore the profile to reconnect this session.");
            }

            var preparation = await agentProvider.PrepareAsync(profile.Value!, workspace.Value!.Path, ct);
            if (!preparation.IsSuccess)
            {
                await MarkUnavailableAsync(record, ct);
                return Result<IReadOnlyList<ChatConfigurationOption>>.Fail(preparation.Error!);
            }

            var runtime = preparation.Value!;
            if (!runtime.Capabilities.SessionHistoryReplay && !runtime.Capabilities.SessionResume)
            {
                await runtime.DisposeAsync();
                await MarkUnavailableAsync(record, ct);
                return Result<IReadOnlyList<ChatConfigurationOption>>.Fail(
                    KitchenErrorCode.ChatSessionUnavailable,
                    "The agent cannot restore this session.",
                    hint: "Start a new chat session. CodeKitchen does not store transcripts.");
            }

            var restored = await runtime.RestoreSessionAsync(
                record.ExternalSessionId!,
                workspace.Value!.Path,
                runtime.Capabilities.SessionHistoryReplay,
                ct);
            if (!restored.IsSuccess)
            {
                await runtime.DisposeAsync();
                await MarkUnavailableAsync(record, ct);
                return Result<IReadOnlyList<ChatConfigurationOption>>.Fail(restored.Error!);
            }

            var updated = record with
            {
                Status = ChatSessionStatus.Idle,
                Capabilities = restored.Value!.Capabilities,
                UpdatedAt = clock.UtcNow
            };
            await SaveRecordAsync(updated, ct);
            var live = new LiveChatSession(updated, restored.Value);
            _sessions[updated.Id] = live;
            live.Publish(new ChatSessionChanged(
                updated.Id,
                clock.UtcNow,
                updated.Title,
                updated.Capabilities,
                updated.Status,
                restored.Value.ConfigurationOptions));
            live.PumpTask = PumpEventsAsync(live, live.PumpCancellation.Token);
            return Result<IReadOnlyList<ChatConfigurationOption>>.Ok(restored.Value!.ConfigurationOptions);
        }
        finally
        {
            orderGate.Release();
        }
    }

    public async Task<Result> SendPromptAsync(ChatPromptRequest request, CancellationToken ct)
    {
        if (!_sessions.TryGetValue(request.SessionId, out var live))
        {
            return Result.Fail(
                KitchenErrorCode.ChatSessionUnavailable,
                "Open this chat session before sending a prompt.");
        }

        if (string.IsNullOrWhiteSpace(request.Text))
        {
            return Result.Fail(KitchenErrorCode.ChatSessionUnavailable, "Enter a message before sending.");
        }

        var orderGate = GetOrderGate(live.Record.OrderNumber);
        await orderGate.WaitAsync(ct);
        try
        {
            var workspace = await GetActiveWorkspaceAsync(live.Record.OrderNumber, ct);
            if (!workspace.IsSuccess)
            {
                return Result.Fail(workspace.Error!);
            }

            if (live.Record.Status is not (ChatSessionStatus.Idle or ChatSessionStatus.Failed))
            {
                return Result.Fail(
                    KitchenErrorCode.ChatLifecycleBlocked,
                    "This session is already working or waiting for input.");
            }

            await UpdateRecordAsync(live, current => current with
            {
                Status = ChatSessionStatus.Working,
                LastTurnCompleted = false,
                UpdatedAt = clock.UtcNow
            }, ct);
            live.Publish(new ChatTurnChanged(
                live.Record.Id,
                clock.UtcNow,
                ChatTurnStatus.Started,
                null));
            live.Publish(StatusChanged(live.Record));
        }
        finally
        {
            orderGate.Release();
        }

        var prompted = await live.Runtime.PromptAsync(request.Text, CancellationToken.None);
        if (!prompted.IsSuccess)
        {
            await UpdateRecordAsync(live, current => current with
            {
                Status = prompted.Error!.Code == KitchenErrorCode.ChatSessionUnavailable
                    ? ChatSessionStatus.Unavailable
                    : ChatSessionStatus.Failed,
                UpdatedAt = clock.UtcNow
            }, CancellationToken.None);
            live.Publish(new ChatTurnChanged(
                live.Record.Id,
                clock.UtcNow,
                ChatTurnStatus.Failed,
                prompted.Error!.Message));
            live.Publish(StatusChanged(live.Record));
            return Result.Fail(prompted.Error!);
        }

        return Result.Ok();
    }

    public async Task<Result> CancelTurnAsync(string sessionId, CancellationToken ct)
    {
        if (!TryGetLiveSession(sessionId, out var live))
        {
            return Result.Fail(KitchenErrorCode.ChatSessionUnavailable, "Open this chat session before cancelling it.");
        }

        if (!live.Record.Capabilities.TurnCancellation)
        {
            return Result.Fail(
                KitchenErrorCode.ChatCapabilityUnsupported,
                "The agent does not support turn cancellation.");
        }

        if (live.Record.Status is not (ChatSessionStatus.Working or ChatSessionStatus.NeedsPermission))
        {
            return Result.Fail(KitchenErrorCode.ChatSessionUnavailable, "This session has no active turn to cancel.");
        }

        return await live.Runtime.CancelTurnAsync(ct);
    }

    public async Task<Result<IReadOnlyList<ChatConfigurationOption>>> SetConfigurationOptionAsync(
        string sessionId,
        ChatConfigurationSetting setting,
        CancellationToken ct)
    {
        if (!TryGetLiveSession(sessionId, out var live))
        {
            return Result<IReadOnlyList<ChatConfigurationOption>>.Fail(
                KitchenErrorCode.ChatSessionUnavailable,
                "Open this chat session before changing its configuration.");
        }

        var orderGate = GetOrderGate(live.Record.OrderNumber);
        await orderGate.WaitAsync(ct);
        try
        {
            if (!TryGetLiveSession(sessionId, out live))
            {
                return Result<IReadOnlyList<ChatConfigurationOption>>.Fail(
                    KitchenErrorCode.ChatSessionUnavailable,
                    "This chat session is no longer connected.");
            }

            var workspace = await GetActiveWorkspaceAsync(live.Record.OrderNumber, ct);
            if (!workspace.IsSuccess)
            {
                return Result<IReadOnlyList<ChatConfigurationOption>>.Fail(workspace.Error!);
            }

            if (!live.Record.Capabilities.AgentConfigurationOptions)
            {
                return Result<IReadOnlyList<ChatConfigurationOption>>.Fail(
                    KitchenErrorCode.ChatCapabilityUnsupported,
                    "The agent does not support session configuration options.");
            }

            var result = await live.Runtime.SetConfigurationOptionAsync(setting, ct);
            if (result.IsSuccess)
            {
                live.Publish(new ChatSessionChanged(
                    live.Record.Id,
                    clock.UtcNow,
                    null,
                    null,
                    null,
                    result.Value));
            }

            return result;
        }
        finally
        {
            orderGate.Release();
        }
    }

    public async Task<Result> RespondToPermissionAsync(
        string sessionId,
        ChatPermissionResponse response,
        CancellationToken ct)
    {
        if (!TryGetLiveSession(sessionId, out var live))
        {
            return Result.Fail(KitchenErrorCode.ChatSessionUnavailable, "Open this chat session to answer the request.");
        }

        if (!live.Record.Capabilities.PermissionResponse)
        {
            return Result.Fail(
                KitchenErrorCode.ChatCapabilityUnsupported,
                "The agent does not support permission responses.");
        }

        if (live.Record.Status != ChatSessionStatus.NeedsPermission)
        {
            return Result.Fail(KitchenErrorCode.ChatSessionUnavailable, "There is no pending permission request.");
        }

        var result = await live.Runtime.RespondToPermissionAsync(response.RequestId, response.OptionId, ct);
        if (result.IsSuccess)
        {
            var hasPendingPermissions = live.ResolvePermission(response.RequestId);
            await UpdateRecordAsync(live, current => current with
            {
                Status = hasPendingPermissions
                    ? ChatSessionStatus.NeedsPermission
                    : ChatSessionStatus.Working,
                UpdatedAt = clock.UtcNow
            }, ct);
            live.Publish(StatusChanged(live.Record));
        }

        return result;
    }

    public Task<Result> RespondToQuestionAsync(
        string sessionId,
        ChatQuestionResponse response,
        CancellationToken ct) =>
        Task.FromResult(Result.Fail(
            KitchenErrorCode.ChatCapabilityUnsupported,
            "Structured agent questions are not supported by this provider."));

    private async Task PumpEventsAsync(LiveChatSession live, CancellationToken ct)
    {
        try
        {
            await foreach (var providerEvent in live.Runtime.ReadEventsAsync(ct))
            {
                var chatEvent = ForLocalSession(providerEvent, live.Record.Id);
                if (chatEvent is ChatPermissionRequest)
                {
                    live.AddPermission(((ChatPermissionRequest)chatEvent).RequestId);
                    await UpdateRecordAsync(live, current => current with
                    {
                        Status = ChatSessionStatus.NeedsPermission,
                        LastTurnCompleted = false,
                        UpdatedAt = clock.UtcNow
                    }, ct);
                    live.Publish(StatusChanged(live.Record));
                }
                else if (chatEvent is ChatTurnChanged { Status: var turnStatus })
                {
                    if (turnStatus != ChatTurnStatus.Started)
                    {
                        live.ClearPermissions();
                    }

                    await UpdateRecordAsync(live, current => current with
                    {
                        Status = turnStatus switch
                        {
                            ChatTurnStatus.Started => ChatSessionStatus.Working,
                            ChatTurnStatus.Completed or ChatTurnStatus.Cancelled => ChatSessionStatus.Idle,
                            ChatTurnStatus.Failed => ChatSessionStatus.Failed,
                            _ => current.Status
                        },
                        LastTurnCompleted = turnStatus == ChatTurnStatus.Completed,
                        UpdatedAt = clock.UtcNow
                    }, ct);
                    live.Publish(StatusChanged(live.Record));
                }
                else if (chatEvent is ChatSessionChanged { Title: { } title })
                {
                    await UpdateRecordAsync(live, current => current with
                    {
                        Title = title,
                        UpdatedAt = clock.UtcNow
                    }, ct);
                }

                live.Publish(chatEvent);
            }

            if (!ct.IsCancellationRequested)
            {
                throw new InvalidOperationException("The agent event stream ended.");
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            if (!ct.IsCancellationRequested)
            {
                logger.LogError(
                    ex,
                    "The agent event stream failed for chat session {ChatSessionId} on order {OrderNumber}.",
                    live.Record.Id,
                    live.Record.OrderNumber);
                await UpdateRecordAsync(live, current => current with
                {
                    Status = ChatSessionStatus.Unavailable,
                    UpdatedAt = clock.UtcNow
                }, CancellationToken.None);
                live.Publish(new ChatTurnChanged(
                    live.Record.Id,
                    clock.UtcNow,
                    ChatTurnStatus.Failed,
                    "The agent connection was interrupted."));
                live.Publish(StatusChanged(live.Record));
            }
        }
    }

    private static ChatEvent ForLocalSession(ChatEvent chatEvent, string sessionId) =>
        chatEvent switch
        {
            ChatMessageChunk item => item with { SessionId = sessionId },
            ChatToolActivity item => item with { SessionId = sessionId },
            ChatPermissionRequest item => item with { SessionId = sessionId },
            ChatQuestionRequest item => item with { SessionId = sessionId },
            ChatTurnChanged item => item with { SessionId = sessionId },
            ChatSessionChanged item => item with { SessionId = sessionId },
            _ => chatEvent
        };

    private static ChatSessionChanged StatusChanged(ChatSessionRecord record) =>
        new(record.Id, record.UpdatedAt, null, record.Capabilities, record.Status, null);

    private bool TryGetLiveSession(string sessionId, out LiveChatSession live) =>
        _sessions.TryGetValue(sessionId, out live!);

    private SemaphoreSlim GetOrderGate(long orderNumber) =>
        _orderGates.GetOrAdd(orderNumber, static _ => new SemaphoreSlim(1, 1));

    private async Task<Result<ChatWorkspace>> GetActiveWorkspaceAsync(long orderNumber, CancellationToken ct)
    {
        await using var uow = await unitOfWorkFactory.BeginAsync(true, ct);
        var order = await uow.Orders.GetAsync(orderNumber, ct);
        if (order is null)
        {
            return Result<ChatWorkspace>.Fail(
                KitchenErrorCode.OrderNotFound,
                $"Order #{orderNumber:D3} does not exist.");
        }

        if (order.Status != OrderStatus.Active)
        {
            return Result<ChatWorkspace>.Fail(
                KitchenErrorCode.InvalidOrderState,
                $"Order #{orderNumber:D3} is {order.Status}; chat requires an active order.");
        }

        var bench = await uow.Benches.GetByOrderAsync(orderNumber, ct);
        if (bench is null
            || bench.AssignedOrderNumber != orderNumber
            || bench.State != BenchState.Occupied
            || !fileSystem.DirectoryExists(bench.Path))
        {
            return Result<ChatWorkspace>.Fail(
                KitchenErrorCode.BenchMissing,
                $"Order #{orderNumber:D3} does not have an available assigned bench.");
        }

        return Result<ChatWorkspace>.Ok(new ChatWorkspace(fileSystem.CanonicalizePath(bench.Path)));
    }

    private async Task<Result<AgentProfile>> FindProfileAsync(string profileId, CancellationToken ct)
    {
        var profiles = await agentProfiles.ListAsync(ct);
        if (!profiles.IsSuccess)
        {
            return Result<AgentProfile>.Fail(profiles.Error!);
        }

        var profile = profiles.Value!.FirstOrDefault(item => string.Equals(item.Id, profileId, StringComparison.Ordinal));
        return profile is null
            ? Result<AgentProfile>.Fail(
                KitchenErrorCode.AgentProfileNotFound,
                "The selected agent profile no longer exists.")
            : Result<AgentProfile>.Ok(profile);
    }

    private async Task<Result<ChatSessionRecord>> ReadRecordAsync(string sessionId, CancellationToken ct)
    {
        await using var uow = await unitOfWorkFactory.BeginAsync(true, ct);
        var record = await uow.ChatSessions.GetAsync(sessionId, ct);
        return record is null
            ? Result<ChatSessionRecord>.Fail(KitchenErrorCode.ChatSessionNotFound, "The chat session does not exist.")
            : Result<ChatSessionRecord>.Ok(record);
    }

    private async Task SaveRecordAsync(ChatSessionRecord record, CancellationToken ct)
    {
        await using var uow = await unitOfWorkFactory.BeginAsync(false, ct);
        await uow.ChatSessions.UpdateAsync(record, ct);
        await uow.CommitAsync(ct);
        PublishOrderStatusChanged(record.OrderNumber);
    }

    private async Task MarkCreationFailedAsync(ChatSessionRecord record, CancellationToken ct)
    {
        await SaveRecordAsync(record with
        {
            Status = ChatSessionStatus.Failed,
            UpdatedAt = clock.UtcNow
        }, ct);
    }

    private async Task UpdateRecordAsync(
        LiveChatSession live,
        Func<ChatSessionRecord, ChatSessionRecord> update,
        CancellationToken ct)
    {
        await live.UpdateRecordAsync(
            unitOfWorkFactory,
            clock,
            update,
            ct);
        PublishOrderStatusChanged(live.Record.OrderNumber);
    }

    private void PublishOrderStatusChanged(long orderNumber)
    {
        var update = new ChatOrderStatusChanged(orderNumber, clock.UtcNow);
        foreach (var subscriber in _orderStatusSubscribers.Values)
        {
            subscriber.Writer.TryWrite(update);
        }
    }

    private async Task MarkUnavailableAsync(ChatSessionRecord record, CancellationToken ct) =>
        await SaveRecordAsync(record with
        {
            Status = ChatSessionStatus.Unavailable,
            UpdatedAt = clock.UtcNow
        }, ct);

    private sealed record ChatWorkspace(string Path);

    private sealed record PreparedChatSession(
        string Id,
        long OrderNumber,
        AgentProfile Profile,
        IAgentPreparation Runtime,
        string? RestoreWarning);
}
