namespace CodeKitchen.FE.Features.Chat.Components;

[QuickMarkup("""
    required ChatConfigurationOption Option;
    bool IsBusy;
    string SelectedValue = "";
    <root>
        <StackPanel Spacing=`KitchenMetrics.InlineGap` MinWidth=190>
            <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.CompactGap`
                        VerticalAlignment=Bottom>
                <ComboBox Header=`Option.Name`
                          ItemsSource=`Option.Values`
                          SelectedItem=`SelectedOption`
                          SelectedItem+=>`selected => SelectedValue = (selected as ChatConfigurationValue)?.Value ?? ""`
                          IsEnabled=`!IsBusy`
                          AutomationProperties.Name=`Option.Name`
                          AutomationProperties.AutomationId=`$"ChatConfig_{Option.Id}"`
                          ItemTemplate=template (ChatConfigurationValue? value) {
                              <TextBlock Text=`ConfigurationValueName(value)` />
                          } />
                <Button Content="Apply" VerticalAlignment=Bottom
                        Visibility=`Vis(IsChanged)`
                        IsEnabled=`!IsBusy`
                        AutomationProperties.Name=`$"Apply {Option.Name}"`
                        AutomationProperties.AutomationId=`$"ChatConfigApply_{Option.Id}"`
                        @Click+=`await ApplyAsync()` />
            </StackPanel>
            <TextBlock Text=`Option.Description ?? ""` TextWrapping=Wrap
                       Foreground=`theme.SecondaryText.Value`
                       Visibility=`Vis(Option.Description is not null)` />
        </StackPanel>
    </root>
    """)]
public sealed partial class ChatConfigurationPicker : IQuickMarkupComponent<UIElement>
{
    private KitchenTheme theme = KitchenTheme.Global;

    private ChatConfigurationValue? SelectedOption =>
        Option.Values.FirstOrDefault(value => value.Value == SelectedValue);

    private bool IsChanged => SelectedValue != Option.CurrentValue;

    public event Func<ChatConfigurationSetting, Task>? Changed;

    [QuickMarkupConstructor]
    private void Ctor()
    {
        SelectedValue = Option.CurrentValue;
        OptionProp.Watch(option => SelectedValue = option.CurrentValue);
        Init();
    }

    private static Visibility Vis(bool condition) =>
        condition ? Visibility.Visible : Visibility.Collapsed;

    private static string ConfigurationValueName(ChatConfigurationValue? value) =>
        value is null
            ? ""
            : value.Group is null
                ? value.Name
                : $"{value.Group} · {value.Name}";

    private async Task ApplyAsync()
    {
        if (IsChanged && Changed is { } changed)
        {
            await changed(new ChatConfigurationSetting(Option.Id, SelectedValue));
        }
    }
}
