using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using CodeKitchen.Agents;
using CodeKitchen.Application.Abstractions.Chat;
using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Contracts.Agents;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace CodeKitchen.Agents.Tests;

public sealed class AcpAgentProviderTests
{
    [Fact]
    public async Task CreatesSessionAndMapsPromptUpdates()
    {
        var processRunner = new FakePersistentProcessRunner();
        var provider = new AcpAgentProvider(processRunner, NullLogger<AcpAgentProvider>.Instance);
        var preparation = await provider.PrepareAsync(Profile, "/bench/01", CancellationToken.None);

        Assert.True(preparation.IsSuccess, preparation.Error?.Message);
        Assert.True(preparation.Value!.Capabilities.SessionHistoryReplay);
        Assert.True(preparation.Value.Capabilities.SessionResume);
        Assert.False(preparation.Value.Capabilities.ImagePromptParts);
        Assert.False(preparation.Value.Capabilities.AgentConfigurationOptions);

        var created = await preparation.Value.CreateSessionAsync("/bench/01", CancellationToken.None);
        Assert.True(created.IsSuccess, created.Error?.Message);
        var session = created.Value!;
        Assert.Equal("external-session", session.ExternalSessionId);

        var prompt = await session.PromptAsync("Inspect this project", CancellationToken.None);
        Assert.True(prompt.IsSuccess, prompt.Error?.Message);

        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await using var events = session.ReadEventsAsync(cancellation.Token).GetAsyncEnumerator();
        Assert.True(await events.MoveNextAsync());
        var message = Assert.IsType<ChatMessageChunk>(events.Current);
        Assert.Equal(ChatMessageRole.Agent, message.Role);
        Assert.Equal("Working on it.", message.Text);
        Assert.True(await events.MoveNextAsync());
        Assert.Equal(ChatTurnStatus.Completed, Assert.IsType<ChatTurnChanged>(events.Current).Status);

        var process = Assert.IsType<FakePersistentProcess>(processRunner.Process);
        Assert.Equal("/bench/01", processRunner.Request?.WorkingDirectory);
        Assert.Equal(
            new[] { "initialize", "session/new", "session/prompt" },
            process.Methods);
        Assert.Contains("\"cwd\":\"/bench/01\"", process.WrittenLines[1]);
        Assert.Contains("\"text\":\"Inspect this project\"", process.WrittenLines[2]);

        await session.DisposeAsync();
        Assert.True(process.IsDisposed);
    }

    [Fact]
    public async Task AdvertisedConfigurationOptionsCanBeReadAndChanged()
    {
        var processRunner = new FakePersistentProcessRunner(supportConfigOptions: true);
        var provider = new AcpAgentProvider(processRunner, NullLogger<AcpAgentProvider>.Instance);
        var preparation = await provider.PrepareAsync(Profile, "/bench/01", CancellationToken.None);

        Assert.True(preparation.IsSuccess, preparation.Error?.Message);
        Assert.True(preparation.Value!.Capabilities.AgentConfigurationOptions);

        var created = await preparation.Value.CreateSessionAsync("/bench/01", CancellationToken.None);
        var session = created.Value!;
        var option = Assert.Single(session.ConfigurationOptions);
        Assert.Equal("model", option.Id);
        Assert.Equal("model-1", option.CurrentValue);
        Assert.Equal(["model-1", "model-2"], option.Values.Select(value => value.Value));

        var changed = await session.SetConfigurationOptionAsync(
            new ChatConfigurationSetting("model", "model-2"),
            CancellationToken.None);

        Assert.True(changed.IsSuccess, changed.Error?.Message);
        Assert.Equal("model-2", Assert.Single(changed.Value!).CurrentValue);
        var process = Assert.IsType<FakePersistentProcess>(processRunner.Process);
        Assert.Contains("session/set_config_option", process.Methods);
        Assert.Contains(process.WrittenLines, line =>
            line.Contains("\"configId\":\"model\"", StringComparison.Ordinal)
            && line.Contains("\"value\":\"model-2\"", StringComparison.Ordinal));
        await session.DisposeAsync();
    }

    [Theory]
    [InlineData("read", ChatToolKind.Read)]
    [InlineData("edit", ChatToolKind.Edit)]
    [InlineData("delete", ChatToolKind.Delete)]
    [InlineData("move", ChatToolKind.Move)]
    [InlineData("search", ChatToolKind.Search)]
    [InlineData("execute", ChatToolKind.Execute)]
    [InlineData("think", ChatToolKind.Think)]
    [InlineData("fetch", ChatToolKind.Fetch)]
    [InlineData("switch_mode", ChatToolKind.SwitchMode)]
    [InlineData("other", ChatToolKind.Other)]
    [InlineData("future_kind", ChatToolKind.Other)]
    public async Task ToolCallUpdatesMapKindAndPreserveTitleAndName(
        string rawKind,
        ChatToolKind expectedKind)
    {
        var processRunner = new FakePersistentProcessRunner
        {
            ToolKindOnPrompt = rawKind
        };
        var provider = new AcpAgentProvider(processRunner, NullLogger<AcpAgentProvider>.Instance);
        var preparation = await provider.PrepareAsync(Profile, "/bench/01", CancellationToken.None);
        var created = await preparation.Value!.CreateSessionAsync("/bench/01", CancellationToken.None);
        var session = created.Value!;

        Assert.True((await session.PromptAsync("Inspect the project", CancellationToken.None)).IsSuccess);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await using var events = session.ReadEventsAsync(cancellation.Token).GetAsyncEnumerator();

        Assert.True(await events.MoveNextAsync());
        var started = Assert.IsType<ChatToolActivity>(events.Current);
        Assert.Equal(expectedKind, started.Kind);
        Assert.Equal("read_file", started.ToolName);
        Assert.Equal("Reading project files", started.Title);
        Assert.Equal(ChatToolStatus.Started, started.Status);

        Assert.True(await events.MoveNextAsync());
        var running = Assert.IsType<ChatToolActivity>(events.Current);
        Assert.Null(running.Kind);
        Assert.Null(running.ToolName);
        Assert.Null(running.Title);
        Assert.Equal(ChatToolStatus.Updated, running.Status);

        Assert.True(await events.MoveNextAsync());
        var completed = Assert.IsType<ChatToolActivity>(events.Current);
        Assert.Equal(ChatToolStatus.Completed, completed.Status);

        await session.DisposeAsync();
    }

    [Fact]
    public async Task MessageChunksWithoutIdsShareAnIdentityUntilTheTurnEnds()
    {
        var processRunner = new FakePersistentProcessRunner(omitMessageIdsOnPrompt: true);
        var provider = new AcpAgentProvider(processRunner, NullLogger<AcpAgentProvider>.Instance);
        var preparation = await provider.PrepareAsync(Profile, "/bench/01", CancellationToken.None);
        var created = await preparation.Value!.CreateSessionAsync("/bench/01", CancellationToken.None);
        var session = created.Value!;
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await using var events = session.ReadEventsAsync(cancellation.Token).GetAsyncEnumerator();

        var firstTurn = await ReadMessageChunksAsync(session, events);
        var secondTurn = await ReadMessageChunksAsync(session, events);

        Assert.Equal(2, firstTurn.Count);
        Assert.Equal(firstTurn[0].MessageId, firstTurn[1].MessageId);
        Assert.Equal("Working on it.", string.Concat(firstTurn.Select(chunk => chunk.Text)));
        Assert.Equal(2, secondTurn.Count);
        Assert.Equal(secondTurn[0].MessageId, secondTurn[1].MessageId);
        Assert.NotEqual(firstTurn[0].MessageId, secondTurn[0].MessageId);
        await session.DisposeAsync();
    }

    [Fact]
    public async Task PermissionResponseCompletesThePendingPrompt()
    {
        var processRunner = new FakePersistentProcessRunner(permissionOnPrompt: true);
        var provider = new AcpAgentProvider(processRunner, NullLogger<AcpAgentProvider>.Instance);
        var preparation = await provider.PrepareAsync(Profile, "/bench/01", CancellationToken.None);
        var created = await preparation.Value!.CreateSessionAsync("/bench/01", CancellationToken.None);
        var session = created.Value!;
        Assert.True(session.Capabilities.PermissionResponse);

        Assert.True((await session.PromptAsync("Run the tests", CancellationToken.None)).IsSuccess);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await using var events = session.ReadEventsAsync(cancellation.Token).GetAsyncEnumerator();
        Assert.True(await events.MoveNextAsync());
        var permission = Assert.IsType<ChatPermissionRequest>(events.Current);
        Assert.Equal("Run tests", permission.Title);
        Assert.Contains("dotnet test", permission.Description);
        Assert.Equal("allow", Assert.Single(permission.Options).Id);

        var response = await session.RespondToPermissionAsync(permission.RequestId, "allow", CancellationToken.None);

        Assert.True(response.IsSuccess, response.Error?.Message);
        Assert.True(await events.MoveNextAsync());
        Assert.IsType<ChatMessageChunk>(events.Current);
        Assert.True(await events.MoveNextAsync());
        Assert.Equal(ChatTurnStatus.Completed, Assert.IsType<ChatTurnChanged>(events.Current).Status);
        var process = Assert.IsType<FakePersistentProcess>(processRunner.Process);
        Assert.Contains(process.WrittenLines, line =>
            line.Contains("\"id\":52", StringComparison.Ordinal)
            && line.Contains("\"optionId\":\"allow\"", StringComparison.Ordinal));
        await session.DisposeAsync();
    }

    [Fact]
    public async Task CancellingTurnAnswersPendingPermissionBeforeSendingCancel()
    {
        var processRunner = new FakePersistentProcessRunner(permissionOnPrompt: true);
        var provider = new AcpAgentProvider(processRunner, NullLogger<AcpAgentProvider>.Instance);
        var preparation = await provider.PrepareAsync(Profile, "/bench/01", CancellationToken.None);
        var created = await preparation.Value!.CreateSessionAsync("/bench/01", CancellationToken.None);
        var session = created.Value!;

        Assert.True((await session.PromptAsync("Run the tests", CancellationToken.None)).IsSuccess);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await using var events = session.ReadEventsAsync(cancellation.Token).GetAsyncEnumerator();
        Assert.True(await events.MoveNextAsync());
        Assert.IsType<ChatPermissionRequest>(events.Current);
        var cancelled = await session.CancelTurnAsync(CancellationToken.None);

        Assert.True(cancelled.IsSuccess, cancelled.Error?.Message);
        Assert.True(await events.MoveNextAsync());
        Assert.Equal(ChatTurnStatus.Cancelled, Assert.IsType<ChatTurnChanged>(events.Current).Status);
        var process = Assert.IsType<FakePersistentProcess>(processRunner.Process);
        var permissionResponseIndex = process.WrittenLines.FindIndex(line =>
            line.Contains("\"id\":52", StringComparison.Ordinal)
            && line.Contains("\"outcome\":\"cancelled\"", StringComparison.Ordinal));
        var cancelIndex = process.Methods.IndexOf("session/cancel");
        Assert.True(permissionResponseIndex >= 0);
        Assert.True(cancelIndex > 0);
        await session.DisposeAsync();
    }

    [Theory]
    [InlineData(true, false, "session/load")]
    [InlineData(false, true, "session/resume")]
    public async Task RestoreUsesOnlyTheAdvertisedMethod(bool load, bool resume, string expectedMethod)
    {
        var processRunner = new FakePersistentProcessRunner(supportLoad: load, supportResume: resume);
        var provider = new AcpAgentProvider(processRunner, NullLogger<AcpAgentProvider>.Instance);
        var preparation = await provider.PrepareAsync(Profile, "/bench/01", CancellationToken.None);

        var restored = await preparation.Value!.RestoreSessionAsync(
            "external-session",
            "/bench/01",
            load,
            CancellationToken.None);

        Assert.True(restored.IsSuccess, restored.Error?.Message);
        Assert.Contains(expectedMethod, Assert.IsType<FakePersistentProcess>(processRunner.Process).Methods);
        await restored.Value!.DisposeAsync();
    }

    private static AgentProfile Profile { get; } =
        new("profile-id", "Test agent", "/agent", ["--stdio"]);

    private static async Task<List<ChatMessageChunk>> ReadMessageChunksAsync(
        IAgentSession session,
        IAsyncEnumerator<ChatEvent> events)
    {
        Assert.True((await session.PromptAsync("Continue", CancellationToken.None)).IsSuccess);
        var chunks = new List<ChatMessageChunk>();
        while (await events.MoveNextAsync())
        {
            if (events.Current is ChatMessageChunk chunk)
            {
                chunks.Add(chunk);
            }
            else if (events.Current is ChatTurnChanged { Status: ChatTurnStatus.Completed })
            {
                return chunks;
            }
        }

        return chunks;
    }

    private sealed class FakePersistentProcessRunner(
        bool permissionOnPrompt = false,
        bool supportLoad = true,
        bool supportResume = true,
        bool omitMessageIdsOnPrompt = false,
        bool supportConfigOptions = false) : IPersistentProcessRunner
    {
        public FakePersistentProcess? Process { get; private set; }

        public PersistentProcessRequest? Request { get; private set; }

        public string? ToolKindOnPrompt { get; set; }

        public Task<IPersistentProcess> StartAsync(PersistentProcessRequest request, CancellationToken ct)
        {
            Request = request;
            Process = new FakePersistentProcess(
                permissionOnPrompt,
                supportLoad,
                supportResume,
                omitMessageIdsOnPrompt,
                supportConfigOptions,
                ToolKindOnPrompt);
            return Task.FromResult<IPersistentProcess>(Process);
        }
    }

    private sealed class FakePersistentProcess(
        bool permissionOnPrompt,
        bool supportLoad,
        bool supportResume,
        bool omitMessageIdsOnPrompt,
        bool supportConfigOptions,
        string? toolKindOnPrompt) : IPersistentProcess
    {
        private readonly Channel<string> _output = Channel.CreateUnbounded<string>();
        private long? _pendingPromptId;

        public List<string> Methods { get; } = [];

        public List<string> WrittenLines { get; } = [];

        public bool IsDisposed { get; private set; }

        public bool HasExited => IsDisposed;

        public async IAsyncEnumerable<string> ReadStandardOutputAsync(
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
        {
            await foreach (var line in _output.Reader.ReadAllAsync(ct))
            {
                yield return line;
            }
        }

        public Task WriteStandardInputLineAsync(string line, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            WrittenLines.Add(line);
            using var document = JsonDocument.Parse(line);
            var root = document.RootElement;
            var id = root.TryGetProperty("id", out var idElement) ? idElement.Clone() : default;
            if (root.TryGetProperty("method", out var methodElement))
            {
                var method = methodElement.GetString()!;
                Methods.Add(method);
                switch (method)
                {
                    case "initialize":
                        WriteResponse(id, new JsonObject
                        {
                            ["protocolVersion"] = 1,
                            ["agentCapabilities"] = new JsonObject
                            {
                                ["loadSession"] = supportLoad,
                                ["promptCapabilities"] = new JsonObject { ["image"] = true },
                                ["sessionCapabilities"] = SessionCapabilities()
                            },
                            ["authMethods"] = new JsonArray()
                        });
                        break;
                    case "session/new":
                        var newSession = new JsonObject { ["sessionId"] = "external-session" };
                        if (supportConfigOptions)
                        {
                            newSession["configOptions"] = ConfigurationOptions();
                        }

                        WriteResponse(id, newSession);
                        break;
                    case "session/load":
                    case "session/resume":
                    case "session/close":
                        WriteResponse(id, new JsonObject());
                        break;
                    case "session/set_config_option":
                        var configParameters = root.GetProperty("params");
                        var value = configParameters.GetProperty("value").GetString()!;
                        WriteResponse(id, new JsonObject { ["configOptions"] = ConfigurationOptions(value) });
                        break;
                    case "session/prompt":
                        _pendingPromptId = id.GetInt64();
                        if (permissionOnPrompt)
                        {
                            _output.Writer.TryWrite("""
                                {"jsonrpc":"2.0","id":52,"method":"session/request_permission","params":{"sessionId":"external-session","toolCall":{"title":"Run tests","rawInput":{"command":"dotnet test"}},"options":[{"optionId":"allow","name":"Allow once","kind":"allow_once"}]}}
                                """);
                        }
                        else
                        {
                            CompletePrompt("end_turn");
                        }

                        break;
                    case "session/cancel":
                        CompletePrompt("cancelled");
                        break;
                }
            }
            else if (root.TryGetProperty("id", out var responseId)
                && responseId.GetInt32() == 52)
            {
                var outcome = root.GetProperty("result").GetProperty("outcome").GetProperty("outcome").GetString();
                CompletePrompt(outcome == "cancelled" ? "cancelled" : "end_turn");
            }

            return Task.CompletedTask;
        }

        private JsonObject SessionCapabilities()
        {
            var capabilities = new JsonObject { ["close"] = new JsonObject() };
            if (supportResume)
            {
                capabilities["resume"] = new JsonObject();
            }

            if (supportConfigOptions)
            {
                capabilities["options"] = new JsonObject();
            }

            return capabilities;
        }

        private static JsonArray ConfigurationOptions(string currentModel = "model-1") =>
            new()
            {
                new JsonObject
                {
                    ["id"] = "model",
                    ["name"] = "Model",
                    ["category"] = "model",
                    ["type"] = "select",
                    ["currentValue"] = currentModel,
                    ["options"] = new JsonArray
                    {
                        new JsonObject { ["value"] = "model-1", ["name"] = "Model 1" },
                        new JsonObject { ["value"] = "model-2", ["name"] = "Model 2" }
                    }
                }
            };

        private void CompletePrompt(string stopReason)
        {
            if (_pendingPromptId is not { } promptId)
            {
                return;
            }

            if (stopReason == "end_turn")
            {
                if (toolKindOnPrompt is { } toolKind)
                {
                    _output.Writer.TryWrite(new JsonObject
                    {
                        ["jsonrpc"] = "2.0",
                        ["method"] = "session/update",
                        ["params"] = new JsonObject
                        {
                            ["sessionId"] = "external-session",
                            ["update"] = new JsonObject
                            {
                                ["sessionUpdate"] = "tool_call",
                                ["toolCallId"] = "tool-1",
                                ["title"] = "Reading project files",
                                ["name"] = "read_file",
                                ["kind"] = toolKind,
                                ["status"] = "pending",
                                ["content"] = new JsonArray
                                {
                                    new JsonObject
                                    {
                                        ["type"] = "content",
                                        ["content"] = new JsonObject
                                        {
                                            ["type"] = "text",
                                            ["text"] = "src/Main.cs"
                                        }
                                    }
                                }
                            }
                        }
                    }.ToJsonString());
                    _output.Writer.TryWrite(new JsonObject
                    {
                        ["jsonrpc"] = "2.0",
                        ["method"] = "session/update",
                        ["params"] = new JsonObject
                        {
                            ["sessionId"] = "external-session",
                            ["update"] = new JsonObject
                            {
                                ["sessionUpdate"] = "tool_call_update",
                                ["toolCallId"] = "tool-1",
                                ["status"] = "in_progress"
                            }
                        }
                    }.ToJsonString());
                    _output.Writer.TryWrite(new JsonObject
                    {
                        ["jsonrpc"] = "2.0",
                        ["method"] = "session/update",
                        ["params"] = new JsonObject
                        {
                            ["sessionId"] = "external-session",
                            ["update"] = new JsonObject
                            {
                                ["sessionUpdate"] = "tool_call_update",
                                ["toolCallId"] = "tool-1",
                                ["status"] = "completed"
                            }
                        }
                    }.ToJsonString());
                }

                if (omitMessageIdsOnPrompt)
                {
                    _output.Writer.TryWrite("""
                        {"jsonrpc":"2.0","method":"session/update","params":{"sessionId":"external-session","update":{"sessionUpdate":"agent_message_chunk","content":{"type":"text","text":"Working "}}}}
                        """);
                    _output.Writer.TryWrite("""
                        {"jsonrpc":"2.0","method":"session/update","params":{"sessionId":"external-session","update":{"sessionUpdate":"agent_message_chunk","content":{"type":"text","text":"on it."}}}}
                        """);
                }
                else
                {
                    _output.Writer.TryWrite("""
                        {"jsonrpc":"2.0","method":"session/update","params":{"sessionId":"external-session","update":{"sessionUpdate":"agent_message_chunk","messageId":"message-1","content":{"type":"text","text":"Working on it."}}}}
                        """);
                }
            }

            WriteResponse(JsonValue.Create(promptId), new JsonObject { ["stopReason"] = stopReason });
            _pendingPromptId = null;
        }

        private void WriteResponse(JsonElement id, JsonObject result) =>
            WriteResponse(JsonNode.Parse(id.GetRawText()), result);

        private void WriteResponse(JsonNode? id, JsonObject result)
        {
            var response = new JsonObject
            {
                ["jsonrpc"] = "2.0",
                ["id"] = id,
                ["result"] = result
            };
            _output.Writer.TryWrite(response.ToJsonString());
        }

        public Task<string> ReadStandardErrorTailAsync() => Task.FromResult(string.Empty);

        public Task TerminateAsync()
        {
            IsDisposed = true;
            _output.Writer.TryComplete();
            return Task.CompletedTask;
        }

        public async ValueTask DisposeAsync() => await TerminateAsync();
    }
}
