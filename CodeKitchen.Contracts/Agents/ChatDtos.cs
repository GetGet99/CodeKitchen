namespace CodeKitchen.Contracts.Agents;

public enum ChatSessionStatus
{
    Creating,
    Idle,
    Working,
    NeedsPermission,
    NeedsQuestion,
    Failed,
    Interrupted,
    Unavailable,
    Closed
}

public sealed record ChatCapabilities(
    bool SessionHistoryReplay,
    bool SessionResume,
    bool SessionClose,
    bool TurnCancellation,
    bool ImagePromptParts,
    bool FilePromptParts,
    bool PermissionResponse,
    bool StructuredQuestionResponse,
    bool AgentConfigurationOptions,
    bool SessionRename,
    bool SessionFork,
    bool SessionDelete);

public sealed record ChatSessionSummary(
    string Id,
    long OrderNumber,
    string AgentProfileId,
    string AgentProfileName,
    string? ExternalSessionId,
    string Title,
    ChatSessionStatus Status,
    bool LastTurnCompleted,
    ChatCapabilities Capabilities,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record CreateChatSessionRequest(long OrderNumber, string AgentProfileId);

public sealed record ChatSessionPreparation(
    string PreparationId,
    ChatCapabilities Capabilities,
    string? RestoreWarning);

public sealed record ChatConfigurationOption(
    string Id,
    string Name,
    string? Description,
    string? Category,
    string CurrentValue,
    IReadOnlyList<ChatConfigurationValue> Values);

public sealed record ChatConfigurationValue(
    string Value,
    string Name,
    string? Description,
    string? Group);

public sealed record ChatConfigurationSetting(string Id, string Value);

public abstract record ChatEvent(string SessionId, DateTimeOffset At);

public sealed record ChatMessageChunk(
    string SessionId,
    DateTimeOffset At,
    string MessageId,
    ChatMessageRole Role,
    string Text,
    bool IsComplete) : ChatEvent(SessionId, At);

public enum ChatMessageRole
{
    User,
    Agent
}

public sealed record ChatToolActivity(
    string SessionId,
    DateTimeOffset At,
    string ToolCallId,
    ChatToolKind? Kind,
    string? ToolName,
    string? Title,
    string? Summary,
    ChatToolStatus Status,
    string? DisplayContent) : ChatEvent(SessionId, At);

public enum ChatToolKind
{
    Read,
    Edit,
    Delete,
    Move,
    Search,
    Execute,
    Think,
    Fetch,
    SwitchMode,
    Other
}

public enum ChatToolStatus
{
    Started,
    Updated,
    Completed,
    Failed
}

public sealed record ChatPermissionRequest(
    string SessionId,
    DateTimeOffset At,
    string RequestId,
    string Title,
    string? Description,
    IReadOnlyList<ChatPermissionOption> Options) : ChatEvent(SessionId, At);

public sealed record ChatPermissionOption(string Id, string Label);

public sealed record ChatQuestionRequest(
    string SessionId,
    DateTimeOffset At,
    string RequestId,
    string Title,
    IReadOnlyList<ChatQuestionField> Fields) : ChatEvent(SessionId, At);

public sealed record ChatQuestionField(
    string Id,
    string Prompt,
    IReadOnlyList<string> Options,
    bool AllowMultiple);

public sealed record ChatTurnChanged(
    string SessionId,
    DateTimeOffset At,
    ChatTurnStatus Status,
    string? Message) : ChatEvent(SessionId, At);

public enum ChatTurnStatus
{
    Started,
    Completed,
    Cancelled,
    Failed
}

public sealed record ChatSessionChanged(
    string SessionId,
    DateTimeOffset At,
    string? Title,
    ChatCapabilities? Capabilities,
    ChatSessionStatus? Status,
    IReadOnlyList<ChatConfigurationOption>? ConfigurationOptions) : ChatEvent(SessionId, At);

public sealed record ChatOrderStatusChanged(long OrderNumber, DateTimeOffset At) : ChatEvent(string.Empty, At);

public sealed record ChatPromptRequest(string SessionId, string Text);

public sealed record ChatPermissionResponse(string RequestId, string OptionId);

public sealed record ChatQuestionResponse(
    string RequestId,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Answers);
