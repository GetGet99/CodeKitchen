using System.Collections.Immutable;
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

        Use **strong**, *emphasis*, `code`, and a [safe link](https://example.com/gallery).

        - bullet one
        1. numbered one

        > quoted sample text

        ---

        ```csharp
        var sample = "gallery";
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
        var kinds = new[]
        {
            ChatToolKind.Read,
            ChatToolKind.Edit,
            ChatToolKind.Delete,
            ChatToolKind.Move,
            ChatToolKind.Search,
            ChatToolKind.Execute,
            ChatToolKind.Think,
            ChatToolKind.Fetch,
            ChatToolKind.SwitchMode,
            ChatToolKind.Other
        };
        var statuses = new[]
        {
            ChatToolStatus.Started,
            ChatToolStatus.Updated,
            ChatToolStatus.Completed,
            ChatToolStatus.Failed
        };
        var activities = new List<ChatToolActivity>();
        for (var index = 0; index < kinds.Length; index++)
        {
            var kind = kinds[index];
            var status = statuses[index % statuses.Length];
            string? toolName = $"gallery_{kind.ToString().ToLowerInvariant()}";
            string? title = $"Gallery {kind} sample";
            string? summary = index == 0 ? "Gallery tool summary for the expanded sample." : null;
            string? content = index == 0 ? "Gallery tool content shown when expanded." : null;
            if (index == 2)
            {
                toolName = null;
            }

            if (index == 3)
            {
                title = null;
            }

            if (index == 4)
            {
                toolName = null;
                title = null;
            }

            activities.Add(new ChatToolActivity(
                SessionId,
                SampleTime.AddMinutes(index),
                $"gallery-tool-{index + 1:D2}",
                kind,
                toolName,
                title,
                summary,
                status,
                content));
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

    public static ChatQuestionView QuestionView(string requestId = "gallery-question-1") =>
        new(QuestionRequest(requestId), ImmutableDictionary<string, IReadOnlyList<string>>.Empty);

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
