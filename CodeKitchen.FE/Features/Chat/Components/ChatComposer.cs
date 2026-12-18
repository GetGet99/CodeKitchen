namespace CodeKitchen.FE.Features.Chat.Components;

[QuickMarkup("""
    string PromptDraft = "";
    required string PlaceholderText;
    required bool CanSend;
    required bool IsSending;
    string? DisabledReason;
    string? Caption;
    string? ErrorText;
    bool ShowStop;
    bool StopEnabled;
    string? StopUnavailableReason;
    <root>
        <StackPanel Spacing=`KitchenMetrics.InlineGap`>
            <Grid ColumnSpacing=`KitchenMetrics.ControlGap` ColumnDefinitions=<>
                <ColumnDefinition />
                <ColumnDefinition Width=Auto />
            </>>
                promptBox = <TextBox PlaceholderText=`PlaceholderText`
                                     AutomationProperties.Name="Message"
                                     AutomationProperties.AutomationId="ChatPrompt"
                                     AcceptsReturn=true TextWrapping=Wrap MinHeight=80 MaxHeight=160
                                     Text<=>`PromptDraft`
                                     IsEnabled=`CanSend && !IsSending` />
                <Button Grid.Column=1 Content="Send"
                        AutomationProperties.AutomationId="ChatSendPrompt"
                        IsEnabled=`CanSend && !IsSending`
                        VerticalAlignment=Bottom @Click+=`await RequestSendAsync()` />
            </Grid>
            <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.ControlGap`>
                if (`DisabledReason is not null`) {
                    <TextBlock Text=`DisabledReason` Foreground=`theme.SecondaryText.Value` TextWrapping=Wrap />
                } else if (`Caption is not null`) {
                    <TextBlock Text=`Caption` Foreground=`theme.SecondaryText.Value` TextWrapping=Wrap />
                } else {
                    <TextBlock Text="Enter sends, Shift+Enter for a new line"
                               Foreground=`theme.SecondaryText.Value` />
                }
                if (`ShowStop`) {
                    <Button Content="Stop turn" AutomationProperties.AutomationId="ChatCancelTurn"
                            AutomationProperties.Name="Stop turn"
                            IsEnabled=`StopEnabled`
                            @Click+=`await RequestStopAsync()` />
                    if (`StopUnavailableReason is not null && !StopEnabled`) {
                        <TextBlock Text=`StopUnavailableReason` Foreground=`theme.SecondaryText.Value`
                                   VerticalAlignment=Center TextWrapping=Wrap />
                    }
                }
            </StackPanel>
            if (`ErrorText is not null`) {
                <InlineError Message=`ErrorText ?? ""` />
            }
        </StackPanel>
    </root>
    """)]
public sealed partial class ChatComposer : IQuickMarkupComponent<UIElement>
{
    private KitchenTheme theme = KitchenTheme.Global;
    private Task? _sendTask;

    public event Func<Task>? SendRequested;

    public event Func<Task>? StopRequested;

    public void FocusInput() => promptBox?.Focus(FocusState.Programmatic);

    [QuickMarkupConstructor]
    private void AttachPromptHandlers()
    {
        Init();
        promptBox.ProcessKeyboardAccelerators += OnPromptProcessKeyboardAccelerators;
    }

    private void OnPromptProcessKeyboardAccelerators(
        object sender,
        Microsoft.UI.Xaml.Input.ProcessKeyboardAcceleratorEventArgs args)
    {
        if (args.Key != Windows.System.VirtualKey.Enter || IsShiftDown())
        {
            return;
        }

        args.Handled = true;
        if (CanSend && !IsSending && SendRequested is { } send)
        {
            _sendTask = send();
        }
    }

    private static bool IsShiftDown()
    {
        return Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(
            Windows.System.VirtualKey.Shift).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);
    }

    private Task RequestSendAsync() =>
        SendRequested is { } send ? send() : Task.CompletedTask;

    private Task RequestStopAsync() =>
        StopRequested is { } stop ? stop() : Task.CompletedTask;
}
