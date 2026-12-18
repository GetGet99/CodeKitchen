namespace CodeKitchen.FE.Features.Chat.Components;

[QuickMarkup("""
    required `IReadOnlyList<AgentProfile>` Profiles;
    required AgentProfile? SelectedProfile;
    required string? RestoreWarning;
    <root>
        <StackPanel Spacing=`KitchenMetrics.ControlGap` MaxWidth=480>
            <ComboBox Header="Agent profile" MinWidth=`KitchenMetrics.FormFieldWidth`
                      ItemsSource=`Profiles`
                      SelectedItem=`SelectedProfile`
                      SelectedItem+=>`selected => SelectedProfile = selected as AgentProfile`
                      AutomationProperties.AutomationId="ChatNewSessionProfile"
                      AutomationProperties.Name="Agent profile"
                      ItemTemplate=template (AgentProfile? profile) {
                          <TextBlock Text=`profile?.DisplayName` />
                      } />
            if (`RestoreWarning is not null`) {
                <TextBlock Text=`RestoreWarning` TextWrapping=Wrap />
                <TextBlock Text="Earlier messages cannot be replayed in this session."
                           Foreground=`theme.SecondaryText.Value` TextWrapping=Wrap />
            }
        </StackPanel>
    </root>
    """)]
public sealed partial class NewChatSessionForm : IQuickMarkupComponent<UIElement>
{
    private KitchenTheme theme = KitchenTheme.Global;
}
