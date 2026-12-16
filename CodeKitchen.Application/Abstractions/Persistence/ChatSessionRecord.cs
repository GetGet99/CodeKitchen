using CodeKitchen.Contracts.Agents;

namespace CodeKitchen.Application.Abstractions.Persistence;

public sealed record ChatSessionRecord(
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
