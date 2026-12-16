namespace CodeKitchen.FE.State;

public enum OrderChatActivity
{
    Unknown,
    NoSessions,
    SessionsIdle,
    Completed,
    Working,
    NeedsPermission,
    NeedsQuestion
}

public sealed record OrderChatStatus(
    OrderChatActivity Activity,
    bool HasUnavailableSession,
    string? Explanation)
{
    public static OrderChatStatus None { get; } = new(OrderChatActivity.NoSessions, false, null);

    public static OrderChatStatus Unknown(string explanation) =>
        new(OrderChatActivity.Unknown, false, explanation);

    public static OrderChatStatus FromSessions(IReadOnlyList<ChatSessionSummary> sessions)
    {
        if (sessions.Count == 0)
        {
            return None;
        }

        var activity = sessions.Any(session => session.Status == ChatSessionStatus.NeedsQuestion)
            ? OrderChatActivity.NeedsQuestion
            : sessions.Any(session => session.Status == ChatSessionStatus.NeedsPermission)
                ? OrderChatActivity.NeedsPermission
                : sessions.Any(session => session.Status == ChatSessionStatus.Working)
                    ? OrderChatActivity.Working
                    : sessions.Any(session => session.LastTurnCompleted)
                        ? OrderChatActivity.Completed
                        : OrderChatActivity.SessionsIdle;

        var unavailable = sessions
            .Where(session => session.Status == ChatSessionStatus.Unavailable
                || !session.Capabilities.SessionHistoryReplay && !session.Capabilities.SessionResume)
            .ToArray();
        var explanation = unavailable.Length == 0
            ? null
            : unavailable.Length == 1
                ? $"Chat session “{unavailable[0].Title}” cannot be restored."
                : $"{unavailable.Length} chat sessions cannot be restored.";

        return new OrderChatStatus(activity, unavailable.Length > 0, explanation);
    }
}
