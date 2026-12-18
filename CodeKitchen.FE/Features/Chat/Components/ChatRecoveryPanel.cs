namespace CodeKitchen.FE.Features.Chat.Components;

[QuickMarkup("""
    required ChatSessionStatus Status;
    <root>
        <Border Background=`theme.AttentionSurface.Value`
                BorderBrush=`theme.Divider.Value` BorderThickness=1
                CornerRadius=`KitchenMetrics.InformationCornerRadius`
                Padding=`KitchenMetrics.CardInsets`
                MaxWidth=`KitchenMetrics.ChatContentMaxWidth`
                HorizontalAlignment=Left>
            <StackPanel Spacing=`KitchenMetrics.CompactGap`>
                <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.IconTextGap`>
                    <SymbolGlyph Symbol=`Symbol.Sync` FontSize=`KitchenMetrics.CompactIconSize`
                                 Foreground=`theme.Caution.Value!` VerticalAlignment=Center
                                 Visibility=`Vis(Status == ChatSessionStatus.Interrupted)` />
                    <SymbolGlyph Symbol=`Symbol.Important` FontSize=`KitchenMetrics.CompactIconSize`
                                 Foreground=`theme.Caution.Value!` VerticalAlignment=Center
                                 Visibility=`Vis(Status == ChatSessionStatus.Unavailable)` />
                    <TextBlock Text=`Status == ChatSessionStatus.Interrupted ? "Chat interrupted" : "Chat unavailable"`
                               FontWeight=`FontWeights.SemiBold` />
                </StackPanel>
                <TextBlock Text=`Status == ChatSessionStatus.Interrupted
                    ? "The connection was lost and the turn did not complete. Reconnect to continue this session."
                    : "This session's metadata was preserved, but it cannot be resumed. Start a new chat or retry opening this session."`
                           TextWrapping=Wrap />
                <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.ControlGap`>
                    <Button Content="Retry" AutomationProperties.AutomationId="ChatSessionRetry"
                            @Click+=`await RequestRetryAsync()` />
                    <Button Content="New chat" AutomationProperties.AutomationId="ChatNewSessionRetry"
                            @Click+=`await RequestNewChatAsync()` />
                </StackPanel>
            </StackPanel>
        </Border>
    </root>
    """)]
public sealed partial class ChatRecoveryPanel : IQuickMarkupComponent<UIElement>
{
    private KitchenTheme theme = KitchenTheme.Global;

    public event Func<Task>? RetryRequested;

    public event Func<Task>? NewChatRequested;

    private static Visibility Vis(bool condition) =>
        condition ? Visibility.Visible : Visibility.Collapsed;

    private Task RequestRetryAsync() =>
        RetryRequested is { } retry ? retry() : Task.CompletedTask;

    private Task RequestNewChatAsync() =>
        NewChatRequested is { } create ? create() : Task.CompletedTask;
}
