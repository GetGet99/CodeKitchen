namespace CodeKitchen.FE.Features.Chat.Components;

[QuickMarkup("""
    required ChatConfigurationOption Option;
    required bool IsBusy;
    required bool IsApplying;
    string? ErrorText;
    string SelectedValue = "";
    <root>
        <StackPanel Spacing=`KitchenMetrics.InlineGap` MinWidth=190>
            <Grid ColumnSpacing=`KitchenMetrics.CompactGap` ColumnDefinitions=<>
                <ColumnDefinition />
                <ColumnDefinition Width=Auto />
                <ColumnDefinition Width=Auto />
            </>>
                <ComboBox Header=`Option.Name`
                          ItemsSource=`Option.Values`
                          SelectedItem=`SelectedOption`
                          SelectedItem+=>`selected => SelectedValue = (selected as ChatConfigurationValue)?.Value ?? ""`
                          IsEnabled=`!IsBusy`
                          AutomationProperties.Name=`Option.Name`
                          AutomationProperties.AutomationId=`$"ChatConfig_{Option.Id}"`
                          ItemTemplate=template (ChatConfigurationValue? value) {
                              <TextBlock Text=`ConfigurationValueName(value)` />
                          }
                          @SelectionChanged+=`await ApplySelectedValueAsync()` />
                if (`IsApplying`) {
                    <StackPanel Grid.Column=1 Orientation=Horizontal Spacing=`KitchenMetrics.CompactGap`
                                VerticalAlignment=Center>
                        <ProgressRing Width=16 Height=16 IsActive=true />
                        <TextBlock Text="Applying…" VerticalAlignment=Center
                                   Foreground=`theme.SecondaryText.Value` />
                    </StackPanel>
                }
                if (`ErrorText is not null && IsChanged`) {
                    <Button Grid.Column=2 Content="Retry" VerticalAlignment=Bottom
                            AutomationProperties.Name=`$"Retry {Option.Name}"`
                            AutomationProperties.AutomationId=`$"ChatConfigRetry_{Option.Id}"`
                            @Click+=`await RetryAsync()` />
                }
            </Grid>
            <TextBlock Text=`ErrorText ?? ""` TextWrapping=Wrap
                       Foreground=`theme.Critical.Value`
                       Visibility=`Vis(ErrorText is not null && IsChanged)` />
            <TextBlock Text=`$"Current value: {CurrentValueName}"` TextWrapping=Wrap
                       Foreground=`theme.SecondaryText.Value`
                       Visibility=`Vis(ErrorText is not null && IsChanged)` />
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

    private string CurrentValueName =>
        Option.Values.FirstOrDefault(value => value.Value == Option.CurrentValue) is { } value
            ? ConfigurationValueName(value)
            : Option.CurrentValue;

    public event Func<ChatConfigurationSetting, Task<bool>>? Changed;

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
        if (IsBusy || Changed is not { } changed)
        {
            return;
        }

        await changed(new ChatConfigurationSetting(Option.Id, SelectedValue));
    }

    private Task ApplySelectedValueAsync() =>
        IsChanged ? ApplyAsync() : Task.CompletedTask;

    private Task RetryAsync() => ApplyAsync();
}
