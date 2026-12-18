using CodeKitchen.FE.DesignSystem.Components;
using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Features.Chat;

public sealed record ChatSessionStatusPresentation(
    string Label,
    Symbol Symbol,
    StatusTone Tone,
    bool ShowProgress);

public static class ChatStatusPresentation
{
    public static ChatSessionStatusPresentation For(ChatSessionStatus status) => status switch
    {
        ChatSessionStatus.Creating => new("Starting", Symbol.Message, StatusTone.Attention, true),
        ChatSessionStatus.Idle => new("Idle", Symbol.Message, StatusTone.Neutral, false),
        ChatSessionStatus.Working => new("Working", Symbol.Message, StatusTone.Attention, true),
        ChatSessionStatus.NeedsPermission =>
            new("Waiting for permission", Symbol.Permissions, StatusTone.Attention, false),
        ChatSessionStatus.NeedsQuestion =>
            new("Waiting for your answer", Symbol.Help, StatusTone.Attention, false),
        ChatSessionStatus.Failed => new("Failed", Symbol.Cancel, StatusTone.Critical, false),
        ChatSessionStatus.Interrupted => new("Interrupted", Symbol.Sync, StatusTone.Caution, false),
        ChatSessionStatus.Unavailable => new("Unavailable", Symbol.Important, StatusTone.Caution, false),
        ChatSessionStatus.Closed => new("Closed", Symbol.Message, StatusTone.Neutral, false),
        _ => new("Unknown", Symbol.Important, StatusTone.Caution, false)
    };

    public static ChatSessionStatusPresentation For(OrderChatActivity activity) => activity switch
    {
        OrderChatActivity.Unknown => new("Chat status unavailable", Symbol.Important, StatusTone.Caution, false),
        OrderChatActivity.NoSessions => new("No chats", Symbol.Message, StatusTone.Neutral, false),
        OrderChatActivity.SessionsIdle => new("Sessions exist", Symbol.Message, StatusTone.Neutral, false),
        OrderChatActivity.Completed => new("Chat turn complete", Symbol.CheckMark, StatusTone.Success, false),
        OrderChatActivity.Working => new("Working", Symbol.Message, StatusTone.Attention, true),
        OrderChatActivity.Starting => new("Starting", Symbol.Message, StatusTone.Attention, true),
        OrderChatActivity.Failed => new("Chat failed", Symbol.Cancel, StatusTone.Critical, false),
        OrderChatActivity.Interrupted => new("Chat interrupted", Symbol.Sync, StatusTone.Caution, false),
        OrderChatActivity.Unavailable => new("Chat unavailable", Symbol.Important, StatusTone.Caution, false),
        OrderChatActivity.NeedsPermission => new("Permission needed", Symbol.Permissions, StatusTone.Attention, false),
        OrderChatActivity.NeedsQuestion => new("Question needed", Symbol.Help, StatusTone.Attention, false),
        _ => new("Chat status unavailable", Symbol.Important, StatusTone.Caution, false)
    };
}
