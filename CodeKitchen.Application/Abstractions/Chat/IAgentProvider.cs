using CodeKitchen.Contracts.Agents;
using CodeKitchen.Contracts.Common;

namespace CodeKitchen.Application.Abstractions.Chat;

public interface IAgentProvider
{
    Task<Result<IAgentPreparation>> PrepareAsync(
        AgentProfile profile,
        string workingDirectory,
        CancellationToken ct);
}

public interface IAgentPreparation : IAsyncDisposable
{
    ChatCapabilities Capabilities { get; }

    IReadOnlyList<string> AuthenticationMethods { get; }

    Task<Result<IAgentSession>> CreateSessionAsync(string workingDirectory, CancellationToken ct);

    Task<Result<IAgentSession>> RestoreSessionAsync(
        string externalSessionId,
        string workingDirectory,
        bool replayHistory,
        CancellationToken ct);
}

public interface IAgentSession : IAsyncDisposable
{
    string ExternalSessionId { get; }

    ChatCapabilities Capabilities { get; }

    IReadOnlyList<ChatConfigurationOption> ConfigurationOptions { get; }

    IAsyncEnumerable<ChatEvent> ReadEventsAsync(CancellationToken ct);

    Task<Result> PromptAsync(string text, CancellationToken ct);

    Task<Result> CancelTurnAsync(CancellationToken ct);

    Task<Result<IReadOnlyList<ChatConfigurationOption>>> SetConfigurationOptionAsync(
        ChatConfigurationSetting setting,
        CancellationToken ct);

    Task<Result> RespondToPermissionAsync(
        string requestId,
        string optionId,
        CancellationToken ct);

    Task<Result> CloseAsync(CancellationToken ct);
}
