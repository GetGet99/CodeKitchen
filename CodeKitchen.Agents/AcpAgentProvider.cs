using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using CodeKitchen.Application.Abstractions.Chat;
using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Contracts.Agents;
using CodeKitchen.Contracts.Common;
using Microsoft.Extensions.Logging;

namespace CodeKitchen.Agents;

public sealed class AcpAgentProvider(
    IPersistentProcessRunner processRunner,
    ILogger<AcpAgentProvider> logger) : IAgentProvider
{
    public async Task<Result<IAgentPreparation>> PrepareAsync(
        AgentProfile profile,
        string workingDirectory,
        CancellationToken ct)
    {
        AcpConnection? connection = null;
        try
        {
            connection = await AcpConnection.StartAsync(profile, workingDirectory, processRunner, ct);
            return Result<IAgentPreparation>.Ok(new AcpPreparation(connection, logger));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            if (connection is not null)
            {
                await connection.DisposeAsync();
            }

            return Result<IAgentPreparation>.Fail(
                KitchenErrorCode.AgentStartupFailed,
                "Agent initialization was cancelled.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "ACP initialization failed for profile {AgentProfileId}.", profile.Id);
            if (connection is not null)
            {
                await connection.DisposeAsync();
            }

            return Result<IAgentPreparation>.Fail(
                KitchenErrorCode.AgentStartupFailed,
                $"Could not initialize agent profile '{profile.DisplayName}'.",
                hint: "Check that the configured executable is available and implements ACP over stdio.");
        }
    }

    private sealed class AcpPreparation(
        AcpConnection connection,
        ILogger<AcpAgentProvider> logger) : IAgentPreparation
    {
        private int _transferred;

        public ChatCapabilities Capabilities => connection.Capabilities;

        public IReadOnlyList<string> AuthenticationMethods => connection.AuthenticationMethods;

        public async Task<Result<IAgentSession>> CreateSessionAsync(string workingDirectory, CancellationToken ct)
        {
            if (Interlocked.CompareExchange(ref _transferred, 1, 0) != 0)
            {
                return Result<IAgentSession>.Fail(
                    KitchenErrorCode.AgentStartupFailed,
                    "This agent preparation has already been used.");
            }

            try
            {
                var externalId = await connection.CreateSessionAsync(workingDirectory, ct);
                return Result<IAgentSession>.Ok(new AcpAgentSession(connection, externalId));
            }
            catch (AcpProtocolException ex)
            {
                logger.LogError(ex, "ACP session creation failed for profile {AgentProfileId}.", connection.ProfileId);
                await connection.DisposeAsync();
                return Result<IAgentSession>.Fail(
                    ex.IsAuthenticationRequired
                        ? KitchenErrorCode.AgentAuthenticationRequired
                        : KitchenErrorCode.AgentStartupFailed,
                    ex.IsAuthenticationRequired
                        ? "The configured agent requires authentication."
                        : "The agent could not create a chat session.",
                    hint: ex.IsAuthenticationRequired
                        ? connection.AuthenticationHint
                        : "Check the agent's local configuration and try again.");
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "ACP session creation failed for profile {AgentProfileId}.", connection.ProfileId);
                await connection.DisposeAsync();
                return Result<IAgentSession>.Fail(
                    KitchenErrorCode.AgentStartupFailed,
                    "The agent could not create a chat session.",
                    hint: "Check the configured executable and retry.");
            }
        }

        public async Task<Result<IAgentSession>> RestoreSessionAsync(
            string externalSessionId,
            string workingDirectory,
            bool replayHistory,
            CancellationToken ct)
        {
            if (Interlocked.CompareExchange(ref _transferred, 1, 0) != 0)
            {
                return Result<IAgentSession>.Fail(
                    KitchenErrorCode.AgentStartupFailed,
                    "This agent preparation has already been used.");
            }

            try
            {
                await connection.RestoreSessionAsync(externalSessionId, workingDirectory, replayHistory, ct);
                return Result<IAgentSession>.Ok(new AcpAgentSession(connection, externalSessionId));
            }
            catch (AcpProtocolException ex)
            {
                logger.LogError(ex, "ACP session restore failed for profile {AgentProfileId}.", connection.ProfileId);
                await connection.DisposeAsync();
                return Result<IAgentSession>.Fail(
                    ex.IsAuthenticationRequired
                        ? KitchenErrorCode.AgentAuthenticationRequired
                        : KitchenErrorCode.ChatSessionUnavailable,
                    ex.IsAuthenticationRequired
                        ? "The configured agent requires authentication."
                        : "The agent could not restore this chat session.",
                    hint: ex.IsAuthenticationRequired
                        ? connection.AuthenticationHint
                        : "The agent may no longer retain this session.");
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "ACP session restore failed for profile {AgentProfileId}.", connection.ProfileId);
                await connection.DisposeAsync();
                return Result<IAgentSession>.Fail(
                    KitchenErrorCode.ChatSessionUnavailable,
                    "The agent could not restore this chat session.",
                    hint: "The agent may no longer retain this session.");
            }
        }

        public ValueTask DisposeAsync() =>
            Volatile.Read(ref _transferred) == 0
                ? connection.DisposeAsync()
                : ValueTask.CompletedTask;
    }

    private sealed class AcpAgentSession(AcpConnection connection, string externalSessionId) : IAgentSession
    {
        public string ExternalSessionId { get; } = externalSessionId;

        public ChatCapabilities Capabilities => connection.Capabilities;

        public IAsyncEnumerable<ChatEvent> ReadEventsAsync(CancellationToken ct) =>
            connection.ReadEventsAsync(ct);

        public async Task<Result> PromptAsync(string text, CancellationToken ct)
        {
            try
            {
                await connection.StartPromptAsync(ExternalSessionId, text, ct);
                return Result.Ok();
            }
            catch (AcpProtocolException)
            {
                return Result.Fail(
                    KitchenErrorCode.ChatSessionUnavailable,
                    "The agent could not accept the prompt.",
                    hint: "Check the agent process and retry when the session is available.");
            }
            catch (Exception)
            {
                return Result.Fail(
                    KitchenErrorCode.ChatSessionUnavailable,
                    "The agent connection was interrupted.",
                    hint: "Reconnect the session before sending another prompt.");
            }
        }

        public async Task<Result> CancelTurnAsync(CancellationToken ct)
        {
            try
            {
                await connection.CancelTurnAsync(ExternalSessionId, ct);
                return Result.Ok();
            }
            catch (Exception)
            {
                return Result.Fail(
                    KitchenErrorCode.ChatSessionUnavailable,
                    "The agent could not cancel the current turn.");
            }
        }

        public async Task<Result> RespondToPermissionAsync(
            string requestId,
            string optionId,
            CancellationToken ct)
        {
            try
            {
                await connection.RespondToPermissionAsync(requestId, optionId, ct);
                return Result.Ok();
            }
            catch (AcpProtocolException)
            {
                return Result.Fail(
                    KitchenErrorCode.ChatSessionUnavailable,
                    "The permission request is no longer available.");
            }
            catch (Exception)
            {
                return Result.Fail(
                    KitchenErrorCode.ChatSessionUnavailable,
                    "The agent could not receive the permission decision.");
            }
        }

        public async Task<Result> CloseAsync(CancellationToken ct)
        {
            if (!Capabilities.SessionClose)
            {
                return Result.Fail(
                    KitchenErrorCode.ChatCapabilityUnsupported,
                    "The agent does not support graceful session close.");
            }

            try
            {
                await connection.CloseSessionAsync(ExternalSessionId, ct);
                return Result.Ok();
            }
            catch (Exception)
            {
                return Result.Fail(
                    KitchenErrorCode.ChatSessionUnavailable,
                    "The agent could not close the chat session.");
            }
        }

        public ValueTask DisposeAsync() => connection.DisposeAsync();
    }

    private sealed class AcpConnection : IAsyncDisposable
    {
        private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);
        private const int MaxTextLength = 16 * 1024;
        private const int MaxPendingPermissions = 64;
        private readonly IPersistentProcess _process;
        private readonly Channel<ChatEvent> _events = Channel.CreateBounded<ChatEvent>(
            new BoundedChannelOptions(256)
            {
                FullMode = BoundedChannelFullMode.DropOldest,
                SingleReader = false,
                SingleWriter = true
            });
        private readonly Dictionary<string, HashSet<string>> _permissions = new(StringComparer.Ordinal);
        private readonly object _permissionGate = new();
        private readonly System.Collections.Concurrent.ConcurrentDictionary<string, PendingRequest> _pending = new();
        private readonly System.Collections.Concurrent.ConcurrentDictionary<(string SessionId, ChatMessageRole Role), string>
            _fallbackMessageIds = new();
        private readonly CancellationTokenSource _readerCancellation = new();
        private readonly Task _readerTask;
        private long _nextId;
        private Exception? _readerError;
        private bool _disposed;

        private AcpConnection(
            IPersistentProcess process,
            string profileId,
            ChatCapabilities capabilities,
            IReadOnlyList<string> authMethods)
        {
            _process = process;
            ProfileId = profileId;
            Capabilities = capabilities;
            AuthenticationMethods = authMethods;
            _readerTask = ReadLoopAsync();
        }

        public ChatCapabilities Capabilities { get; }

        public string ProfileId { get; }

        public IReadOnlyList<string> AuthenticationMethods { get; }

        public string AuthenticationHint => AuthenticationMethods.Count == 0
            ? "Authenticate with the installed agent, then retry."
            : $"Authenticate with the installed agent using one of these methods: {string.Join(", ", AuthenticationMethods)}.";

        public static async Task<AcpConnection> StartAsync(
            AgentProfile profile,
            string workingDirectory,
            IPersistentProcessRunner processRunner,
            CancellationToken ct)
        {
            var process = await processRunner.StartAsync(
                new PersistentProcessRequest(profile.ExecutablePath, profile.Arguments, workingDirectory),
                ct);
            AcpConnection? connection = null;
            try
            {
                var response = await RequestAsync(process, "initialize", new JsonObject
                {
                    ["protocolVersion"] = 1,
                    ["clientCapabilities"] = new JsonObject(),
                    ["clientInfo"] = new JsonObject
                    {
                        ["name"] = "CodeKitchen",
                        ["title"] = "CodeKitchen",
                        ["version"] = "0.1.0"
                    }
                }, ct);
                if (response.GetProperty("protocolVersion").GetInt32() != 1)
                {
                    throw new AcpProtocolException("Unsupported ACP protocol version.");
                }

                var caps = ReadCapabilities(response);
                var authMethods = ReadAuthMethods(response);
                connection = new AcpConnection(process, profile.Id, caps, authMethods);
                return connection;
            }
            catch
            {
                if (connection is not null)
                {
                    await connection.DisposeAsync();
                }
                else
                {
                    await process.DisposeAsync();
                }

                throw;
            }
        }

        private static async Task<JsonElement> RequestAsync(
            IPersistentProcess process,
            string method,
            JsonObject parameters,
            CancellationToken ct)
        {
            using var timeout = CreateRequestTimeout(ct);
            var id = 0;
            var request = new JsonObject
            {
                ["jsonrpc"] = "2.0",
                ["id"] = id,
                ["method"] = method,
                ["params"] = parameters
            };
            await process.WriteStandardInputLineAsync(request.ToJsonString(), timeout.Token);

            await foreach (var line in process.ReadStandardOutputAsync(timeout.Token))
            {
                using var document = JsonDocument.Parse(line);
                var root = document.RootElement;
                if (!root.TryGetProperty("id", out var responseId) || responseId.GetInt32() != id)
                {
                    continue;
                }

                if (root.TryGetProperty("error", out var error))
                {
                    throw CreateProtocolException(error);
                }

                return root.GetProperty("result").Clone();
            }

            throw new AcpProtocolException("The agent exited during initialization.");
        }

        private static ChatCapabilities ReadCapabilities(JsonElement initializeResult)
        {
            var agent = initializeResult.TryGetProperty("agentCapabilities", out var agentCapabilities)
                ? agentCapabilities
                : default;
            var session = agent.ValueKind == JsonValueKind.Object
                && agent.TryGetProperty("sessionCapabilities", out var sessionCapabilities)
                ? sessionCapabilities
                : default;
            var canLoad = agent.ValueKind == JsonValueKind.Object
                && agent.TryGetProperty("loadSession", out var load)
                && load.ValueKind == JsonValueKind.True;

            return new ChatCapabilities(
                canLoad,
                HasCapability(session, "resume"),
                HasCapability(session, "close"),
                true,
                false,
                false,
                true,
                false,
                false,
                false,
                false,
                false);
        }

        private static bool HasCapability(JsonElement capabilities, string name) =>
            capabilities.ValueKind == JsonValueKind.Object
            && capabilities.TryGetProperty(name, out var capability)
            && capability.ValueKind is JsonValueKind.Object or JsonValueKind.True;

        private static IReadOnlyList<string> ReadAuthMethods(JsonElement initializeResult)
        {
            if (!initializeResult.TryGetProperty("authMethods", out var methods)
                || methods.ValueKind != JsonValueKind.Array)
            {
                return [];
            }

            return methods.EnumerateArray()
                .Select(method => method.TryGetProperty("name", out var name) ? name.GetString() : null)
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Select(name => name!)
                .Select(Bound)
                .Take(16)
                .ToArray();
        }

        public async Task<string> CreateSessionAsync(string workingDirectory, CancellationToken ct)
        {
            var result = await RequestAsync("session/new", new JsonObject
            {
                ["cwd"] = workingDirectory,
                ["mcpServers"] = new JsonArray()
            }, ct);
            return result.GetProperty("sessionId").GetString()
                ?? throw new AcpProtocolException("The agent returned an invalid session id.");
        }

        public async Task RestoreSessionAsync(
            string externalSessionId,
            string workingDirectory,
            bool replayHistory,
            CancellationToken ct)
        {
            if (replayHistory && !Capabilities.SessionHistoryReplay)
            {
                throw new AcpProtocolException("History replay is not supported.");
            }

            if (!replayHistory && !Capabilities.SessionResume)
            {
                throw new AcpProtocolException("Session resume is not supported.");
            }

            var parameters = new JsonObject
            {
                ["sessionId"] = externalSessionId,
                ["cwd"] = workingDirectory,
                ["mcpServers"] = new JsonArray()
            };
            await RequestAsync(replayHistory ? "session/load" : "session/resume", parameters, ct);
        }

        public async Task StartPromptAsync(string sessionId, string text, CancellationToken ct)
        {
            _fallbackMessageIds.TryRemove((sessionId, ChatMessageRole.User), out _);
            _fallbackMessageIds.TryRemove((sessionId, ChatMessageRole.Agent), out _);
            var prompt = new JsonArray();
            prompt.Add((JsonNode?)new JsonObject
            {
                ["type"] = "text",
                ["text"] = text
            });
            await SendTrackedRequestAsync(
                "session/prompt",
                new JsonObject
                {
                    ["sessionId"] = sessionId,
                    ["prompt"] = prompt
                },
                sessionId,
                ct);
        }

        public async Task CancelTurnAsync(string sessionId, CancellationToken ct)
        {
            await CancelPendingPermissionsAsync(ct);
            await SendNotificationAsync("session/cancel", new JsonObject { ["sessionId"] = sessionId }, ct);
        }

        public async Task CloseSessionAsync(string sessionId, CancellationToken ct) =>
            await RequestAsync("session/close", new JsonObject { ["sessionId"] = sessionId }, ct);

        public async Task RespondToPermissionAsync(string requestId, string optionId, CancellationToken ct)
        {
            JsonElement rawId;
            lock (_permissionGate)
            {
                if (!_permissions.TryGetValue(requestId, out var options) || !options.Contains(optionId))
                {
                    throw new AcpProtocolException("The permission request or option is no longer available.");
                }

                using var requestIdDocument = JsonDocument.Parse(requestId);
                rawId = requestIdDocument.RootElement.Clone();
                _permissions.Remove(requestId);
            }

            await WritePermissionResponseAsync(rawId, optionId, cancelled: false, ct);
        }

        private async Task CancelPendingPermissionsAsync(CancellationToken ct)
        {
            KeyValuePair<string, HashSet<string>>[] pending;
            lock (_permissionGate)
            {
                pending = _permissions.ToArray();
                _permissions.Clear();
            }

            foreach (var permission in pending)
            {
                using var idDocument = JsonDocument.Parse(permission.Key);
                await WritePermissionResponseAsync(idDocument.RootElement, null, cancelled: true, ct);
            }
        }

        private async Task WritePermissionResponseAsync(
            JsonElement id,
            string? optionId,
            bool cancelled,
            CancellationToken ct)
        {
            var outcome = new JsonObject { ["outcome"] = cancelled ? "cancelled" : "selected" };
            if (optionId is not null)
            {
                outcome["optionId"] = optionId;
            }

            var response = new JsonObject
            {
                ["jsonrpc"] = "2.0",
                ["id"] = JsonNode.Parse(id.GetRawText()),
                ["result"] = new JsonObject { ["outcome"] = outcome }
            };
            using var timeout = CreateRequestTimeout(ct);
            await _process.WriteStandardInputLineAsync(response.ToJsonString(), timeout.Token);
        }

        private async Task<JsonElement> RequestAsync(string method, JsonObject parameters, CancellationToken ct)
        {
            if (_readerError is not null)
            {
                throw new AcpProtocolException("The agent connection is unavailable.");
            }

            var id = Interlocked.Increment(ref _nextId);
            var idText = id.ToString(CultureInfo.InvariantCulture);
            var completion = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
            if (!_pending.TryAdd(idText, new PendingRequest(method, null, completion)))
            {
                throw new InvalidOperationException("The ACP request identifier was already in use.");
            }

            try
            {
                using var timeout = CreateRequestTimeout(ct);
                var request = new JsonObject
                {
                    ["jsonrpc"] = "2.0",
                    ["id"] = id,
                    ["method"] = method,
                    ["params"] = parameters
                };
                await _process.WriteStandardInputLineAsync(request.ToJsonString(), timeout.Token);
                return await completion.Task.WaitAsync(timeout.Token);
            }
            finally
            {
                _pending.TryRemove(idText, out _);
            }
        }

        private async Task SendTrackedRequestAsync(
            string method,
            JsonObject parameters,
            string sessionId,
            CancellationToken ct)
        {
            if (_readerError is not null)
            {
                throw new AcpProtocolException("The agent connection is unavailable.");
            }

            var id = Interlocked.Increment(ref _nextId);
            var idText = id.ToString(CultureInfo.InvariantCulture);
            if (!_pending.TryAdd(idText, new PendingRequest(method, sessionId, null)))
            {
                throw new InvalidOperationException("The ACP request identifier was already in use.");
            }

            var request = new JsonObject
            {
                ["jsonrpc"] = "2.0",
                ["id"] = id,
                ["method"] = method,
                ["params"] = parameters
            };
            try
            {
                using var timeout = CreateRequestTimeout(ct);
                await _process.WriteStandardInputLineAsync(request.ToJsonString(), timeout.Token);
            }
            catch
            {
                _pending.TryRemove(idText, out _);
                throw;
            }
        }

        private async Task SendNotificationAsync(string method, JsonObject parameters, CancellationToken ct)
        {
            var notification = new JsonObject
            {
                ["jsonrpc"] = "2.0",
                ["method"] = method,
                ["params"] = parameters
            };
            using var timeout = CreateRequestTimeout(ct);
            await _process.WriteStandardInputLineAsync(notification.ToJsonString(), timeout.Token);
        }

        private static CancellationTokenSource CreateRequestTimeout(CancellationToken ct)
        {
            var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(RequestTimeout);
            return timeout;
        }

        private async Task ReadLoopAsync()
        {
            try
            {
                await foreach (var line in _process.ReadStandardOutputAsync(_readerCancellation.Token))
                {
                    using var document = JsonDocument.Parse(line);
                    var message = document.RootElement;
                    if (message.TryGetProperty("id", out var id)
                        && message.TryGetProperty("method", out var methodElement))
                    {
                        await HandleIncomingRequestAsync(id, methodElement.GetString(), message);
                    }
                    else if (message.TryGetProperty("id", out id))
                    {
                        var key = id.GetRawText();
                        if (_pending.TryGetValue(key, out var completion))
                        {
                            if (message.TryGetProperty("error", out var error))
                            {
                                if (completion.Method == "session/prompt" && completion.SessionId is { } sessionId)
                                {
                                    _events.Writer.TryWrite(new ChatTurnChanged(
                                        sessionId,
                                        DateTimeOffset.UtcNow,
                                        ChatTurnStatus.Failed,
                                        "The agent could not complete the prompt."));
                                }

                                completion.Completion?.TrySetException(CreateProtocolException(error));
                            }
                            else if (message.TryGetProperty("result", out var result))
                            {
                                if (completion.Method == "session/prompt" && completion.SessionId is { } sessionId)
                                {
                                    _events.Writer.TryWrite(MapPromptCompletion(sessionId, result));
                                }

                                completion.Completion?.TrySetResult(result.Clone());
                            }
                            else
                            {
                                completion.Completion?.TrySetException(
                                    new AcpProtocolException("The agent returned an invalid response."));
                            }

                            _pending.TryRemove(key, out _);
                        }
                    }
                    else if (message.TryGetProperty("method", out methodElement)
                        && string.Equals(methodElement.GetString(), "session/update", StringComparison.Ordinal)
                        && message.TryGetProperty("params", out var parameters))
                    {
                        if (TryMapUpdate(parameters) is { } update)
                        {
                            _events.Writer.TryWrite(update);
                        }
                    }
                }

                throw new AcpProtocolException("The agent process exited.");
            }
            catch (Exception ex)
            {
                _readerError = ex;
                foreach (var pending in _pending.Values)
                {
                    if (pending.Method == "session/prompt" && pending.SessionId is { } sessionId)
                    {
                        _events.Writer.TryWrite(new ChatTurnChanged(
                            sessionId,
                            DateTimeOffset.UtcNow,
                            ChatTurnStatus.Failed,
                            "The agent connection was interrupted."));
                    }

                    pending.Completion?.TrySetException(
                        new AcpProtocolException("The agent connection was interrupted."));
                }

                _events.Writer.TryComplete(ex);
            }
        }

        private async Task HandleIncomingRequestAsync(JsonElement id, string? method, JsonElement message)
        {
            if (string.Equals(method, "session/request_permission", StringComparison.Ordinal)
                && message.TryGetProperty("params", out var parameters)
                && TryMapPermission(parameters, id, out var permission, out var options))
            {
                var requestId = id.GetRawText();
                lock (_permissionGate)
                {
                    if (_permissions.Count >= MaxPendingPermissions)
                    {
                        _permissions.Remove(_permissions.Keys.First());
                    }

                    _permissions[requestId] = options;
                }

                _events.Writer.TryWrite(permission);
                return;
            }

            var error = new JsonObject
            {
                ["jsonrpc"] = "2.0",
                ["id"] = JsonNode.Parse(id.GetRawText()),
                ["error"] = new JsonObject
                {
                    ["code"] = -32601,
                    ["message"] = "Method not supported."
                }
            };
            await _process.WriteStandardInputLineAsync(error.ToJsonString(), CancellationToken.None);
        }

        private static bool TryMapPermission(
            JsonElement parameters,
            JsonElement id,
            out ChatPermissionRequest permission,
            out HashSet<string> optionIds)
        {
            permission = null!;
            optionIds = new HashSet<string>(StringComparer.Ordinal);
            if (!parameters.TryGetProperty("sessionId", out var sessionId)
                || sessionId.ValueKind != JsonValueKind.String
                || !parameters.TryGetProperty("options", out var rawOptions)
                || rawOptions.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            var options = new List<ChatPermissionOption>();
            foreach (var option in rawOptions.EnumerateArray())
            {
                if (!option.TryGetProperty("optionId", out var optionId)
                    || optionId.ValueKind != JsonValueKind.String
                    || !option.TryGetProperty("name", out var name)
                    || name.ValueKind != JsonValueKind.String)
                {
                    continue;
                }

                var value = optionId.GetString()!;
                optionIds.Add(value);
                options.Add(new ChatPermissionOption(value, Bound(name.GetString()!)));
            }

            if (options.Count == 0)
            {
                return false;
            }

            var title = "The agent requests permission";
            if (parameters.TryGetProperty("toolCall", out var toolCall)
                && toolCall.TryGetProperty("title", out var rawTitle)
                && rawTitle.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(rawTitle.GetString()))
            {
                title = Bound(rawTitle.GetString()!);
            }

            var description = parameters.TryGetProperty("toolCall", out toolCall)
                && toolCall.TryGetProperty("rawInput", out var rawInput)
                && rawInput.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined)
                    ? Bound($"Requested input: {rawInput.GetRawText()}")
                    : null;
            permission = new ChatPermissionRequest(
                sessionId.GetString()!,
                DateTimeOffset.UtcNow,
                id.GetRawText(),
                title,
                description,
                options);
            return true;
        }

        private ChatEvent? TryMapUpdate(JsonElement parameters)
        {
            try
            {
                if (!parameters.TryGetProperty("sessionId", out var sessionId)
                    || sessionId.ValueKind != JsonValueKind.String
                    || !parameters.TryGetProperty("update", out var update)
                    || !update.TryGetProperty("sessionUpdate", out var kind))
                {
                    return null;
                }

                var localSessionId = sessionId.GetString()!;
                var at = DateTimeOffset.UtcNow;
                return kind.GetString() switch
                {
                    "user_message_chunk" => MapMessage(localSessionId, at, update, ChatMessageRole.User),
                    "agent_message_chunk" => MapMessage(localSessionId, at, update, ChatMessageRole.Agent),
                    "tool_call" => MapTool(localSessionId, at, update, initial: true),
                    "tool_call_update" => MapTool(localSessionId, at, update, initial: false),
                    "session_info_update" => new ChatSessionChanged(
                        localSessionId,
                        at,
                        ReadString(update, "title"),
                        null,
                        null),
                    _ => null
                };
            }
            catch (JsonException)
            {
                return null;
            }
            catch (InvalidOperationException)
            {
                return null;
            }
        }

        private ChatEvent? MapMessage(
            string sessionId,
            DateTimeOffset at,
            JsonElement update,
            ChatMessageRole role)
        {
            var text = ReadContentText(update);
            if (text is null)
            {
                return null;
            }

            return new ChatMessageChunk(
                sessionId,
                at,
                ReadString(update, "messageId") ?? GetFallbackMessageId(sessionId, role),
                role,
                Bound(text),
                false);
        }

        private string GetFallbackMessageId(string sessionId, ChatMessageRole role) =>
            _fallbackMessageIds.GetOrAdd(
                (sessionId, role),
                static key => $"acp-{key.SessionId}-{key.Role}-{Guid.NewGuid():N}");

        private static ChatEvent? MapTool(
            string sessionId,
            DateTimeOffset at,
            JsonElement update,
            bool initial)
        {
            var callId = ReadString(update, "toolCallId");
            if (string.IsNullOrWhiteSpace(callId))
            {
                return null;
            }

            var statusText = ReadString(update, "status");
            var status = statusText switch
            {
                "in_progress" => ChatToolStatus.Updated,
                "completed" => ChatToolStatus.Completed,
                "failed" => ChatToolStatus.Failed,
                "pending" => ChatToolStatus.Started,
                _ => initial ? ChatToolStatus.Started : ChatToolStatus.Updated
            };
            var content = ReadToolContent(update);
            return new ChatToolActivity(
                sessionId,
                at,
                callId,
                Bound(ReadString(update, "title") ?? "Agent activity"),
                content,
                status,
                content);
        }

        private static string? ReadToolContent(JsonElement update)
        {
            if (!update.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            var text = new List<string>();
            foreach (var item in content.EnumerateArray())
            {
                if (item.TryGetProperty("content", out var nested)
                    && nested.TryGetProperty("type", out var type)
                    && type.GetString() == "text"
                    && nested.TryGetProperty("text", out var value)
                    && value.ValueKind == JsonValueKind.String)
                {
                    text.Add(value.GetString()!);
                }
                else if (item.TryGetProperty("type", out type)
                    && type.GetString() == "text"
                    && item.TryGetProperty("text", out value)
                    && value.ValueKind == JsonValueKind.String)
                {
                    text.Add(value.GetString()!);
                }
            }

            return text.Count == 0 ? null : Bound(string.Join(Environment.NewLine, text));
        }

        private static string? ReadContentText(JsonElement update) =>
            update.TryGetProperty("content", out var content)
            && content.ValueKind == JsonValueKind.Object
            && content.TryGetProperty("type", out var type)
            && type.GetString() == "text"
            && content.TryGetProperty("text", out var text)
            && text.ValueKind == JsonValueKind.String
                ? text.GetString()
                : null;

        private static string? ReadString(JsonElement element, string property) =>
            element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;

        private static string Bound(string value) =>
            value.Length <= MaxTextLength ? value : value[..MaxTextLength];

        private static AcpProtocolException CreateProtocolException(JsonElement error)
        {
            var authRequired = error.TryGetProperty("code", out var code)
                && code.TryGetInt32(out var errorCode)
                && errorCode == -32000;
            return new AcpProtocolException("The agent returned a protocol error.", authRequired);
        }

        private static ChatTurnChanged MapPromptCompletion(string sessionId, JsonElement result)
        {
            var status = result.TryGetProperty("stopReason", out var stopReason)
                ? stopReason.GetString() switch
                {
                    "cancelled" => ChatTurnStatus.Cancelled,
                    "end_turn" or "max_tokens" or "max_turn_requests" or "refusal" => ChatTurnStatus.Completed,
                    _ => ChatTurnStatus.Failed
                }
                : ChatTurnStatus.Failed;
            return new ChatTurnChanged(
                sessionId,
                DateTimeOffset.UtcNow,
                status,
                status == ChatTurnStatus.Failed ? "The agent returned an unsupported turn result." : null);
        }

        public async IAsyncEnumerable<ChatEvent> ReadEventsAsync(
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
        {
            await foreach (var item in _events.Reader.ReadAllAsync(ct))
            {
                yield return item;
            }
        }

        public async ValueTask DisposeAsync()
        {
            if (_disposed)
            {
                return;
            }

            _readerCancellation.Cancel();
            await _process.DisposeAsync();
            await _readerTask;
            _readerCancellation.Dispose();
            _events.Writer.TryComplete();
            _disposed = true;
        }
    }

    private sealed class AcpProtocolException(string message, bool isAuthenticationRequired = false)
        : Exception(message)
    {
        public bool IsAuthenticationRequired { get; } = isAuthenticationRequired;
    }

    private sealed record PendingRequest(
        string Method,
        string? SessionId,
        TaskCompletionSource<JsonElement>? Completion);
}
