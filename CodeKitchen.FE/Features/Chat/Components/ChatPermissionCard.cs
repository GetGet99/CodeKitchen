namespace CodeKitchen.FE.Features.Chat.Components;

[QuickMarkup("""
    required ChatPermissionRequest Request;
    required bool CanRespond;
    <root>
        <StackPanel Spacing=`KitchenMetrics.CompactGap`
                    MaxWidth=`KitchenMetrics.ContentMaxWidth`
                    HorizontalAlignment=Left>
            <TextBlock Text=`Request.Title` FontWeight=`FontWeights.SemiBold`
                       TextWrapping=Wrap />
            <TextBlock Text=`Request.Description ?? ""` TextWrapping=Wrap />
            if (`CanRespond`) {
                <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.CompactGap`>
                    foreach (var option in `Request.Options`; `option.Id`) {
                        <Button Content=`option.Label`
                                AutomationProperties.AutomationId=`$"ChatPermission_{Request.RequestId}_{option.Id}"`
                                @Click+=`await RequestOptionAsync(Request, option.Id)` />
                    }
                </StackPanel>
            } else {
                <TextBlock Text="This client cannot answer this permission request."
                           TextWrapping=Wrap />
            }
        </StackPanel>
    </root>
    """)]
public sealed partial class ChatPermissionCard : IQuickMarkupComponent<UIElement>
{
    public event Func<ChatPermissionRequest, string, Task>? OptionChosen;

    private Task RequestOptionAsync(ChatPermissionRequest request, string optionId) =>
        OptionChosen is { } chosen ? chosen(request, optionId) : Task.CompletedTask;
}
