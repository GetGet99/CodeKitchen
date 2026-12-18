namespace CodeKitchen.FE.State;

public enum OrderChatActivity
{
    Unknown,
    NoSessions,
    SessionsIdle,
    Completed,
    Working,
    Starting,
    Failed,
    Interrupted,
    Unavailable,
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

        var open = sessions
            .Where(session => session.Status != ChatSessionStatus.Closed)
            .ToArray();
        var activity =
            open.Any(session => session.Status == ChatSessionStatus.NeedsQuestion)
                ? OrderChatActivity.NeedsQuestion
                : open.Any(session => session.Status == ChatSessionStatus.NeedsPermission)
                    ? OrderChatActivity.NeedsPermission
                    : open.Any(session => session.Status == ChatSessionStatus.Working)
                        ? OrderChatActivity.Working
                        : open.Any(session => session.Status == ChatSessionStatus.Creating)
                            ? OrderChatActivity.Starting
                            : open.Any(session => session.Status == ChatSessionStatus.Failed)
                                ? OrderChatActivity.Failed
                                : open.Any(session => session.Status == ChatSessionStatus.Interrupted)
                                    ? OrderChatActivity.Interrupted
                                    : open.Any(session => session.Status == ChatSessionStatus.Unavailable)
                                        ? OrderChatActivity.Unavailable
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
