namespace CodeKitchen.FE.State;

public enum ChatComposerDisabledReason
{
    Enabled,
    FailedRetry,
    Starting,
    Working,
    PermissionNeeded,
    QuestionNeeded,
    Interrupted,
    Unavailable,
    Closed,
    ReadOnlyFinished,
    Sending,
    NoSession
}

public enum ChatStopPresentation
{
    Available,
    UnavailableDuringQuestion,
    Hidden
}

public static class ChatComposerPresentation
{
    public static ChatComposerDisabledReason ComposerReason(
        ChatSessionStatus? status,
        bool canCreateSessions,
        bool isSending)
    {
        if (isSending)
        {
            return ChatComposerDisabledReason.Sending;
        }

        if (status is null)
        {
            return ChatComposerDisabledReason.NoSession;
        }

        if (!canCreateSessions)
        {
            return ChatComposerDisabledReason.ReadOnlyFinished;
        }

        return status.Value switch
        {
            ChatSessionStatus.Creating => ChatComposerDisabledReason.Starting,
            ChatSessionStatus.Idle => ChatComposerDisabledReason.Enabled,
            ChatSessionStatus.Working => ChatComposerDisabledReason.Working,
            ChatSessionStatus.NeedsPermission => ChatComposerDisabledReason.PermissionNeeded,
            ChatSessionStatus.NeedsQuestion => ChatComposerDisabledReason.QuestionNeeded,
            ChatSessionStatus.Failed => ChatComposerDisabledReason.FailedRetry,
            ChatSessionStatus.Interrupted => ChatComposerDisabledReason.Interrupted,
            ChatSessionStatus.Unavailable => ChatComposerDisabledReason.Unavailable,
            ChatSessionStatus.Closed => ChatComposerDisabledReason.Closed,
            _ => ChatComposerDisabledReason.Unavailable
        };
    }

    public static bool IsComposerEnabled(ChatComposerDisabledReason reason) =>
        reason is ChatComposerDisabledReason.Enabled or ChatComposerDisabledReason.FailedRetry;

    public static string? ComposerReasonText(ChatComposerDisabledReason reason) => reason switch
    {
        ChatComposerDisabledReason.Enabled => null,
        ChatComposerDisabledReason.FailedRetry => "Last turn failed — sending retries the turn",
        ChatComposerDisabledReason.Starting => "Starting session…",
        ChatComposerDisabledReason.Working => "Agent is working",
        ChatComposerDisabledReason.PermissionNeeded => "Waiting for your permission answer",
        ChatComposerDisabledReason.QuestionNeeded => "Waiting for your answer",
        ChatComposerDisabledReason.Interrupted => "Connection lost. Reconnect to continue.",
        ChatComposerDisabledReason.Unavailable => "Session unavailable.",
        ChatComposerDisabledReason.Closed => "This session is closed.",
        ChatComposerDisabledReason.ReadOnlyFinished => "This order is finished and read-only.",
        ChatComposerDisabledReason.Sending => "Sending…",
        ChatComposerDisabledReason.NoSession => null,
        _ => null
    };

    public static ChatStopPresentation StopPresentation(
        ChatCapabilities? capabilities,
        ChatSessionStatus? status)
    {
        if (capabilities is not { TurnCancellation: true } || status is null)
        {
            return ChatStopPresentation.Hidden;
        }

        return status.Value switch
        {
            ChatSessionStatus.Working or ChatSessionStatus.NeedsPermission =>
                ChatStopPresentation.Available,
            ChatSessionStatus.NeedsQuestion => ChatStopPresentation.UnavailableDuringQuestion,
            _ => ChatStopPresentation.Hidden
        };
    }

    public static string? StopUnavailableReason(ChatStopPresentation presentation) =>
        presentation == ChatStopPresentation.UnavailableDuringQuestion
            ? "Answer the question to stop the turn"
            : null;

    public static string? RestoreCautionText(ChatCapabilities? capabilities)
    {
        if (capabilities is null || capabilities.SessionHistoryReplay)
        {
            return null;
        }

        return capabilities.SessionResume
            ? "Agent can resume its context; earlier messages cannot be replayed"
            : "This session cannot be restored after its connection closes";
    }
}
