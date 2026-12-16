using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Contracts.Agents;

namespace CodeKitchen.Application.Mapping;

public static class ChatSessionMapping
{
    public static ChatSessionSummary ToSummary(ChatSessionRecord session) =>
        new(
            session.Id,
            session.OrderNumber,
            session.AgentProfileId,
            session.AgentProfileName,
            session.ExternalSessionId,
            session.Title,
            session.Status,
            session.LastTurnCompleted,
            session.Capabilities,
            session.CreatedAt,
            session.UpdatedAt);
}
