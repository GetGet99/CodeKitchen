using CodeKitchen.Contracts.Agents;
using CodeKitchen.FE.DesignSystem.Components;

namespace CodeKitchen.FE.Features.Chat.Components;

[QuickMarkup("""
    required ChatToolActivity Activity;
    <Grid ColumnSpacing=`KitchenMetrics.IconTextGap` ColumnDefinitions=<>
        <ColumnDefinition Width=Auto />
        <ColumnDefinition Width=Auto />
        <ColumnDefinition />
        <ColumnDefinition Width=Auto />
    </>>
        <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.CompactGap`
                    VerticalAlignment=Center>
            if (`IsToolBusy(Activity.Status)`) {
                <ProgressRing Width=14 Height=14 IsActive=true
                              Foreground=`ToolStatusBrush(Activity.Status)` />
            } else {
                <SymbolGlyph Symbol=`ToolStatusSymbol(Activity.Status)`
                             FontSize=`KitchenMetrics.CompactIconSize`
                             Foreground=`ToolStatusBrush(Activity.Status)` />
            }
        </StackPanel>
        <StackPanel Grid.Column=1 VerticalAlignment=Center>
            <SymbolGlyph Symbol=`ToolKindSymbol(Activity.Kind)`
                         FontSize=`KitchenMetrics.CompactIconSize`
                         Foreground=`theme.SecondaryText.Value!` />
        </StackPanel>
        <TextBlock Grid.Column=2 Text=`ToolTitle(Activity)` FontWeight=`FontWeights.SemiBold`
                   TextTrimming=CharacterEllipsis />
        <TextBlock Grid.Column=3 Text=`ActivityTime(Activity)`
                   Foreground=`theme.SecondaryText.Value`
                   HorizontalAlignment=Right VerticalAlignment=Center
                   TextTrimming=CharacterEllipsis />
    </Grid>
    """)]
public sealed partial class ChatToolActivityHeader : IQuickMarkupComponent<UIElement>
{
    private KitchenTheme theme = KitchenTheme.Global;

    internal static string AccessibilityName(ChatToolActivity activity)
    {
        var toolName = string.IsNullOrWhiteSpace(activity.ToolName) ? "" : $", {activity.ToolName}";
        return $"{ToolKindLabel(activity.Kind)}: {ToolTitle(activity)}{toolName}, {ToolStatusText(activity.Status)}";
    }

    internal static string ActivityTime(ChatToolActivity activity) =>
        activity.At.ToLocalTime().ToString("t");

    private static bool IsToolBusy(ChatToolStatus status) =>
        status is ChatToolStatus.Started or ChatToolStatus.Updated;

    private static string ToolTitle(ChatToolActivity activity) =>
        !string.IsNullOrWhiteSpace(activity.Title)
            ? activity.Title
            : ToolKindFallback(activity.Kind);

    internal static string TechnicalDetails(ChatToolActivity activity)
    {
        var details = new List<string>();
        if (!string.IsNullOrWhiteSpace(activity.ToolName))
        {
            details.Add($"Tool: {activity.ToolName}");
        }

        if (activity.Kind is not null)
        {
            details.Add($"Kind: {ToolKindLabel(activity.Kind)}");
        }

        details.Add($"Status: {ToolStatusText(activity.Status)}");
        if (!string.IsNullOrWhiteSpace(activity.ToolCallId))
        {
            details.Add($"Call ID: {activity.ToolCallId}");
        }

        return string.Join(" · ", details);
    }

    private static string ToolKindLabel(ChatToolKind? kind) => kind switch
    {
        null => "Activity",
        ChatToolKind.Read => "Read",
        ChatToolKind.Edit => "Edit",
        ChatToolKind.Delete => "Delete",
        ChatToolKind.Move => "Move",
        ChatToolKind.Search => "Search",
        ChatToolKind.Execute => "Execute",
        ChatToolKind.Think => "Think",
        ChatToolKind.Fetch => "Fetch",
        ChatToolKind.SwitchMode => "Switch mode",
        ChatToolKind.Other => "Other",
        _ => "Activity"
    };

    private Brush ToolStatusBrush(ChatToolStatus status) => status switch
    {
        ChatToolStatus.Started => theme.SecondaryText.Value!,
        ChatToolStatus.Updated => theme.Caution.Value!,
        ChatToolStatus.Completed => theme.Success.Value!,
        ChatToolStatus.Failed => theme.Critical.Value!,
        _ => theme.SecondaryText.Value!
    };

    private static string ToolKindFallback(ChatToolKind? kind) => kind switch
    {
        ChatToolKind.Read => "Reading",
        ChatToolKind.Edit => "Editing",
        ChatToolKind.Delete => "Deleting",
        ChatToolKind.Move => "Moving",
        ChatToolKind.Search => "Searching",
        ChatToolKind.Execute => "Running command",
        ChatToolKind.Think => "Thinking",
        ChatToolKind.Fetch => "Fetching",
        ChatToolKind.SwitchMode => "Switching mode",
        _ => "Agent activity"
    };

    private static Symbol ToolKindSymbol(ChatToolKind? kind) => kind switch
    {
        ChatToolKind.Read => Symbol.OpenLocal,
        ChatToolKind.Edit => Symbol.Edit,
        ChatToolKind.Delete => Symbol.Delete,
        ChatToolKind.Move => Symbol.Forward,
        ChatToolKind.Search => Symbol.Find,
        ChatToolKind.Execute => Symbol.Terminal,
        ChatToolKind.Think => Symbol.Bullets,
        ChatToolKind.Fetch => Symbol.Globe,
        ChatToolKind.SwitchMode => Symbol.Setting,
        _ => Symbol.More
    };

    private static Symbol ToolStatusSymbol(ChatToolStatus status) => status switch
    {
        ChatToolStatus.Completed => Symbol.CheckMark,
        ChatToolStatus.Failed => Symbol.Cancel,
        _ => Symbol.Help
    };

    private static string ToolStatusText(ChatToolStatus status) => status switch
    {
        ChatToolStatus.Started => "Pending",
        ChatToolStatus.Updated => "In progress",
        ChatToolStatus.Completed => "Completed",
        ChatToolStatus.Failed => "Failed",
        _ => "Updated"
    };
}
