using CodeKitchen.Contracts.Agents;
using CodeKitchen.Contracts.Benches;
using CodeKitchen.Contracts.Orders;
using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Gallery;

public static class GallerySampleData
{
    public static readonly DateTimeOffset SampleTime = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    public static readonly DateTimeOffset LaterTime = SampleTime.AddHours(1);

    public const string SessionId = "gallery-session";

    public const string MarkdownSample = """
        # Gallery heading

        Use **strong**, *emphasis*, ***strong emphasis***, ~~struck~~, `code`, **_nested emphasis_**, and a [safe link](https://example.com/gallery).

        | Name | Value |
        | --- | --- |
        | alpha | first gallery row |
        | beta | second gallery row |

        - bullet one
        - [ ] unfinished gallery task
        - [x] finished gallery task
        1. numbered one

        > quoted sample text

        An [unsafe link](javascript:alert(1)) and an image ![gallery alt text](https://example.com/gallery.png).

        ---

        ```csharp
        var sample = "gallery"; // a very long gallery code line that must scroll horizontally instead of wrapping into prose
        ```
        """;

    public static string BenchPath(long number) => $"/gallery/benches/bench-{number:D3}";

    public static IReadOnlyList<OrderCard> OrderCardsByStatus()
    {
        var statuses = new[]
        {
            OrderStatus.Planned,
            OrderStatus.Active,
            OrderStatus.Paused,
            OrderStatus.Served,
            OrderStatus.Abandoned
        };
        var cards = new List<OrderCard>();
        for (var index = 0; index < statuses.Length; index++)
        {
            var status = statuses[index];
            var number = index + 1;
            cards.Add(new OrderCard(
                number,
                $"Gallery order — {status} sample",
                status,
                status is OrderStatus.Active or OrderStatus.Paused or OrderStatus.Served
                    ? $"gallery/order-{number:D3}"
                    : null,
                "main",
                status == OrderStatus.Active
                    ? new BenchRef(number, BenchPath(number), BenchState.Occupied, BenchHealth.Ok)
                    : status == OrderStatus.Paused
                        ? new BenchRef(number, BenchPath(number), BenchState.Ready, BenchHealth.Ok)
                        : null,
                SampleTime,
                status is OrderStatus.Active or OrderStatus.Paused or OrderStatus.Served or OrderStatus.Abandoned
                    ? SampleTime.AddMinutes(5)
                    : null,
                status is OrderStatus.Served or OrderStatus.Abandoned ? LaterTime : null,
                null));
        }

        return cards;
    }

    public static IReadOnlyList<OrderCard> PlannedCards() =>
    [
        new OrderCard(101, "Gallery order — planned, startable", OrderStatus.Planned, null, null, null, SampleTime, null, null, null),
        new OrderCard(102, "Gallery order — planned, blocked", OrderStatus.Planned, null, null, null, SampleTime, null, null, null)
    ];

    public static IReadOnlyList<OrderCard> ActiveCards() =>
    [
        new OrderCard(201, "Gallery order — active, healthy bench", OrderStatus.Active, "gallery/order-201", "main",
            new BenchRef(1, BenchPath(1), BenchState.Occupied, BenchHealth.Ok), SampleTime, SampleTime, null, null),
        new OrderCard(202, "Gallery order — active, dirty bench", OrderStatus.Active, "gallery/order-202", "main",
            new BenchRef(2, BenchPath(2), BenchState.Occupied, BenchHealth.Dirty), SampleTime, SampleTime, null, null),
        new OrderCard(203, "Gallery order — active, no bench", OrderStatus.Active, "gallery/order-203", "main",
            null, SampleTime, SampleTime, null, null),
        new OrderCard(204, "Gallery order — active, diagnostic", OrderStatus.Active, "gallery/order-204", "main",
            new BenchRef(4, BenchPath(4), BenchState.Occupied, BenchHealth.Ok), SampleTime, SampleTime, null,
            "Gallery diagnostic: bench needs a recheck.")
    ];

    public static IReadOnlyList<OrderChatStatus> ChatStatuses()
    {
        var activities = new[]
        {
            OrderChatActivity.Unknown,
            OrderChatActivity.NoSessions,
            OrderChatActivity.SessionsIdle,
            OrderChatActivity.Completed,
            OrderChatActivity.Working,
            OrderChatActivity.Starting,
            OrderChatActivity.Failed,
            OrderChatActivity.Interrupted,
            OrderChatActivity.Unavailable,
            OrderChatActivity.NeedsPermission,
            OrderChatActivity.NeedsQuestion
        };
        return activities
            .Select(activity => new OrderChatStatus(
                activity,
                false,
                activity == OrderChatActivity.Unknown ? "Gallery sample: chat status unavailable." : null))
            .ToArray();
    }

    public static OrderChatStatus UnavailableChatStatus() =>
        new(OrderChatActivity.SessionsIdle, true, "Gallery chat session cannot be restored.");

    public static IReadOnlyList<BenchInfo> Benches()
    {
        var states = new[] { BenchState.Available, BenchState.Preparing, BenchState.Ready, BenchState.Occupied };
        var healths = new[] { BenchHealth.Ok, BenchHealth.Dirty, BenchHealth.Missing, BenchHealth.Broken };
        var benches = new List<BenchInfo>();
        var number = 0;
        foreach (var state in states)
        {
            foreach (var health in healths)
            {
                number++;
                var assigned = state is BenchState.Occupied or BenchState.Preparing;
                benches.Add(new BenchInfo(
                    number,
                    state,
                    health,
                    BenchPath(number),
                    assigned ? 200 + number : null,
                    SampleTime,
                    SampleTime,
                    health is BenchHealth.Missing or BenchHealth.Broken
                        ? $"Gallery diagnostic: bench is {health}."
                        : null));
            }
        }

        return benches;
    }

    public static IReadOnlyList<KitchenCapacity> Capacities() =>
    [
        new KitchenCapacity(2, 18, 15, 20),
        new KitchenCapacity(15, 5, 15, 20),
        new KitchenCapacity(20, 0, 15, 20)
    ];

    public static IReadOnlyList<ChatToolActivity> ToolActivities()
    {
        var kinds = Enum.GetValues<ChatToolKind>();
        var statuses = Enum.GetValues<ChatToolStatus>();
        var activities = new List<ChatToolActivity>();
        for (var kindIndex = 0; kindIndex < kinds.Length; kindIndex++)
        {
            for (var statusIndex = 0; statusIndex < statuses.Length; statusIndex++)
            {
                var kind = kinds[kindIndex];
                var status = statuses[statusIndex];
                string? toolName = $"gallery_{kind.ToString().ToLowerInvariant()}";
                string? title = $"Gallery {kind} sample";
                if (kindIndex == 2)
                {
                    toolName = null;
                }

                if (kindIndex == 3)
                {
                    title = null;
                }

                if (kindIndex == 4)
                {
                    toolName = null;
                    title = null;
                }

                var isFailed = status == ChatToolStatus.Failed;
                string? summary = isFailed
                    ? $"Gallery {kind} failed: the sample operation did not complete."
                    : kindIndex == 0 && status == ChatToolStatus.Completed
                        ? "Gallery tool summary for the expanded sample."
                        : kindIndex == 0 && status == ChatToolStatus.Started
                            ? "Gallery summary without content."
                            : null;
                string? content = isFailed
                    ? kind == ChatToolKind.Execute
                        ? "gallery failure: a very long tool output line that must scroll horizontally instead of wrapping into prose and remains selectable"
                        : $"Gallery {kind} failure output shown when expanded."
                    : kindIndex == 0 && status == ChatToolStatus.Completed
                        ? "Gallery tool content shown when expanded."
                        : null;
                activities.Add(new ChatToolActivity(
                    SessionId,
                    SampleTime.AddMinutes(kindIndex * 4 + statusIndex),
                    $"gallery-tool-{kindIndex + 1:D2}-{status.ToString().ToLowerInvariant()}",
                    kind,
                    toolName,
                    title,
                    summary,
                    status,
                    content));
            }
        }

        return activities;
    }

    public static ChatConfigurationOption ConfigurationOption(string id = "model") =>
        new(
            id,
            "Model",
            "Gallery sample model picker.",
            null,
            "model-1",
            [
                new ChatConfigurationValue("model-1", "Model 1", null, null),
                new ChatConfigurationValue("model-2", "Model 2", null, "Gallery")
            ]);

    public static ChatCapabilities Capabilities(bool enabled) =>
        new(
            enabled,
            enabled,
            true,
            enabled,
            false,
            false,
            enabled,
            enabled,
            enabled,
            false,
            false,
            false);

    public static ChatSessionSummary SessionSummary(bool capabilityEnabled) =>
        new(
            SessionId,
            201,
            "gallery-profile",
            "Gallery agent",
            "gallery-external-session",
            "Gallery chat session",
            ChatSessionStatus.Idle,
            false,
            Capabilities(capabilityEnabled),
            SampleTime,
            LaterTime);

    public static ChatPermissionRequest PermissionRequest(string requestId = "gallery-permission-1") =>
        new(
            SessionId,
            SampleTime,
            requestId,
            "Gallery permission — run tests",
            "Gallery sample: the agent wants to run the test suite.",
            [
                new ChatPermissionOption("allow_once", "Allow once"),
                new ChatPermissionOption("allow_always", "Allow always"),
                new ChatPermissionOption("reject", "Reject")
            ]);

    public static ChatQuestionRequest QuestionRequest(string requestId = "gallery-question-1") =>
        new(
            SessionId,
            SampleTime,
            requestId,
            "Gallery question — choose options",
            [
                new ChatQuestionField("features", "Gallery features", ["Alpha", "Beta"], true),
                new ChatQuestionField("base", "Gallery base", ["main", "develop"], false)
            ]);

    public static ChatCapabilities CapabilitiesFor(bool historyReplay, bool resume) =>
        new(historyReplay, resume, true, true, false, false, true, true, true, false, false, false);

    public static ChatSessionSummary SessionWithStatus(
        ChatSessionStatus status,
        string suffix,
        bool historyReplay = true,
        bool resume = false) =>
        new(
            $"gallery-session-{suffix}",
            201,
            "gallery-profile",
            "Gallery agent",
            "gallery-external-session",
            $"Gallery chat session — {status}",
            status,
            status == ChatSessionStatus.Idle,
            CapabilitiesFor(historyReplay, resume),
            SampleTime,
            LaterTime);

    public static IReadOnlyList<ChatSessionSummary> SessionStatusSamples() =>
        Enum.GetValues<ChatSessionStatus>()
            .Select(status => SessionWithStatus(status, status.ToString().ToLowerInvariant()))
            .ToList();

    public static IReadOnlyList<AgentProfile> AgentProfiles() =>
    [
        new AgentProfile("gallery-profile", "Gallery agent", "/gallery/agent", [])
    ];

    public static ChatPermissionItem PermissionItem(ChatPermissionRequest request, ChatRequestState state = ChatRequestState.Pending, string? resolved = null) =>
        new(request.RequestId, request.At, request.Title, request.Description, request.Options, state, resolved, null);

    public static ChatPermissionItem PendingPermissionItem() => PermissionItem(PermissionRequest());

    public static ChatPermissionItem ResolvedPermissionItem() =>
        PermissionItem(PermissionRequest("gallery-permission-resolved"), ChatRequestState.Resolved, "Allow once");

    public static ChatPermissionItem ManyOptionsPermissionItem()
    {
        var request = PermissionRequest("gallery-permission-many") with
        {
            Options =
            [
                new ChatPermissionOption("allow_once", "Allow once"),
                new ChatPermissionOption("allow_workspace", "Allow in workspace"),
                new ChatPermissionOption("allow_always", "Allow always"),
                new ChatPermissionOption("reject_once", "Reject once"),
                new ChatPermissionOption("reject_always", "Reject always"),
                new ChatPermissionOption("ask_later", "Ask me later"),
                new ChatPermissionOption("allow_shell", "Allow shell commands"),
                new ChatPermissionOption("deny", "Deny")
            ]
        };
        return PermissionItem(request);
    }

    public static ChatPermissionItem ZeroOptionsPermissionItem() =>
        PermissionItem(PermissionRequest("gallery-permission-zero") with { Options = [] });

    public static ChatPermissionItem LongPermissionItem() =>
        PermissionItem(PermissionRequest("gallery-permission-long") with
        {
            Title = "Gallery permission — a deliberately long title that must wrap inside the card without clipping any of the request text",
            Description = "Gallery sample: the agent wants to run a long and detailed operation whose description wraps across multiple lines inside the permission card on narrow windows."
        });

    public static ChatQuestionItem QuestionItem(
        ChatQuestionRequest request,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? selections = null,
        ChatRequestState state = ChatRequestState.Pending,
        IReadOnlyDictionary<string, IReadOnlyList<string>>? resolved = null) =>
        new(
            request.RequestId,
            request.At,
            request.Title,
            request.Fields,
            selections ?? new Dictionary<string, IReadOnlyList<string>>(),
            state,
            resolved,
            null);

    public static ChatQuestionItem PendingQuestionItem() => QuestionItem(QuestionRequest());

    public static ChatQuestionItem SelectedQuestionItem() =>
        QuestionItem(
            QuestionRequest("gallery-question-selected"),
            new Dictionary<string, IReadOnlyList<string>>
            {
                ["features"] = ["Alpha"],
                ["base"] = ["main"]
            });

    public static ChatQuestionItem PartialQuestionItem() =>
        QuestionItem(
            QuestionRequest("gallery-question-partial"),
            new Dictionary<string, IReadOnlyList<string>> { ["features"] = ["Beta"] });

    public static ChatQuestionItem ResolvedQuestionItem()
    {
        var answers = new Dictionary<string, IReadOnlyList<string>>
        {
            ["features"] = ["Alpha", "Beta"],
            ["base"] = ["develop"]
        };
        return QuestionItem(
            QuestionRequest("gallery-question-resolved"),
            answers,
            ChatRequestState.Resolved,
            answers);
    }

    public static ChatTranscript CreateTranscript()
    {
        var transcript = new ChatTranscript();
        transcript.AppendMessage(new ChatMessageChunk(
            SessionId, SampleTime, "gallery-user-1", ChatMessageRole.User, "Gallery sample prompt.", true));
        transcript.AddTurn(new ChatTurnChanged(SessionId, SampleTime.AddMinutes(1), ChatTurnStatus.Started, null));
        transcript.UpsertTool(ToolActivities()[0] with
        {
            ToolCallId = "gallery-transcript-tool",
            Title = "Gallery transcript tool"
        });
        transcript.AppendMessage(new ChatMessageChunk(
            SessionId, SampleTime.AddMinutes(2), "gallery-agent-1", ChatMessageRole.Agent, MarkdownSample, true));
        transcript.UpsertPermission(PermissionRequest());
        transcript.UpsertQuestion(QuestionRequest());
        transcript.AddTurn(new ChatTurnChanged(SessionId, SampleTime.AddMinutes(3), ChatTurnStatus.Completed, null));
        return transcript;
    }

    public static IReadOnlyList<string> BaseRefOptions() => ["main", "develop", "gallery/base-ref"];

    public static BenchRemovalPrompt AvailableRemovalPrompt()
    {
        var bench = Benches().First(item => item.State == BenchState.Available && item.Health == BenchHealth.Ok);
        return BenchRemovalPrompt.For(bench);
    }

    public static BenchRemovalPrompt DirtyRemovalPrompt()
    {
        var bench = Benches().First(item => item.State == BenchState.Available && item.Health == BenchHealth.Dirty);
        return BenchRemovalPrompt.For(bench);
    }
}
