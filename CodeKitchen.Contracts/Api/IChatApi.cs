using CodeKitchen.Contracts.Agents;
using CodeKitchen.Contracts.Common;

namespace CodeKitchen.Contracts.Api;

public interface IChatApi
{
    Task<Result<IReadOnlyList<ChatSessionSummary>>> ListSessionsAsync(long orderNumber, CancellationToken ct);

    Task<Result<ChatSessionSummary>> GetSessionAsync(string sessionId, CancellationToken ct);

    Task<Result<ChatSessionPreparation>> PrepareSessionAsync(CreateChatSessionRequest request, CancellationToken ct);

    Task<Result<ChatSessionSummary>> CreateSessionAsync(
        string preparationId,
        bool acceptRestoreWarning,
        CancellationToken ct);

    Task<Result> CancelPreparationAsync(string preparationId, CancellationToken ct);

    IAsyncEnumerable<ChatOrderStatusChanged> SubscribeOrderStatusAsync(CancellationToken ct);

    IAsyncEnumerable<ChatEvent> SubscribeAsync(string sessionId, CancellationToken ct);

    Task<Result<IReadOnlyList<ChatConfigurationOption>>> OpenSessionAsync(
        string sessionId,
        CancellationToken ct);

    Task<Result> SendPromptAsync(ChatPromptRequest request, CancellationToken ct);

    Task<Result> CancelTurnAsync(string sessionId, CancellationToken ct);

    Task<Result<IReadOnlyList<ChatConfigurationOption>>> SetConfigurationOptionAsync(
        string sessionId,
        ChatConfigurationSetting setting,
        CancellationToken ct);

    Task<Result> RespondToPermissionAsync(
        string sessionId,
        ChatPermissionResponse response,
        CancellationToken ct);

    Task<Result> RespondToQuestionAsync(
        string sessionId,
        ChatQuestionResponse response,
        CancellationToken ct);
}
