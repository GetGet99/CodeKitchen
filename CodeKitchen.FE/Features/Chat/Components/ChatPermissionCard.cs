using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Features.Chat.Components;

[QuickMarkup("""
    required ChatPermissionItem Item;
    required bool CanRespond;
    <root>
        <Border Background=`theme.InformationSurface.Value`
                BorderBrush=`theme.InformationStroke.Value`
                BorderThickness=1
                CornerRadius=`KitchenMetrics.InformationCornerRadius`
                Padding=`KitchenMetrics.CardInsets`
                MaxWidth=`KitchenMetrics.ChatContentMaxWidth`
                HorizontalAlignment=Left>
            <StackPanel Spacing=`KitchenMetrics.CompactGap`>
                <Grid ColumnSpacing=`KitchenMetrics.IconTextGap` ColumnDefinitions=<>
                    <ColumnDefinition Width=Auto />
                    <ColumnDefinition />
                </>>
                    <SymbolGlyph Symbol=`Symbol.Permissions` FontSize=`KitchenMetrics.CompactIconSize`
                                 Foreground=`theme.Attention.Value!` VerticalAlignment=Center />
                    <TextBlock Grid.Column=1 Text=`Item.Title` FontWeight=`FontWeights.SemiBold`
                               TextWrapping=Wrap />
                </Grid>
                <TextBlock Text=`Item.Description ?? ""` TextWrapping=Wrap
                           Visibility=`Vis(Item.Description is not null)` />
                if (`Item.State == ChatRequestState.Resolved`) {
                    <TextBlock Text=`$"You chose: {Item.ResolvedOptionLabel ?? ""}"` TextWrapping=Wrap
                               AutomationProperties.AutomationId=`$"ChatPermissionResolved_{Item.Id}"` />
                } else if (`!CanRespond`) {
                    <TextBlock Text="This client cannot answer this permission request."
                               TextWrapping=Wrap />
                } else if (`Item.Options.Count == 0`) {
                    <TextBlock Text="No options provided." TextWrapping=Wrap />
                } else {
                    <WrapPanel>
                        foreach (var option in `Item.Options`; `option.Id`) {
                            <Button Content=`option.Label` Margin=`new Thickness(0,0,KitchenMetrics.CompactGap,KitchenMetrics.CompactGap)`
                                    Style=`PermissionButtonStyle(Item, option)`
                                    AutomationProperties.AutomationId=`$"ChatPermission_{Item.Id}_{option.Id}"`
                                    AutomationProperties.Name=`$"{Item.Title}: {option.Label}"`
                                    IsEnabled=`Item.State != ChatRequestState.Submitting`
                                    @Click+=`await RequestOptionAsync(Item.Id, option.Id)` />
                        }
                    </WrapPanel>
                    if (`Item.State == ChatRequestState.Submitting`) {
                        <TextBlock Text="Sending…" Foreground=`theme.SecondaryText.Value` />
                    }
                }
                if (`Item.ErrorText is not null`) {
                    <TextBlock Text=`Item.ErrorText` Foreground=`theme.Critical.Value` TextWrapping=Wrap
                               AutomationProperties.AutomationId=`$"ChatPermissionError_{Item.Id}"` />
                }
            </StackPanel>
        </Border>
    </root>
    """)]
public sealed partial class ChatPermissionCard : IQuickMarkupComponent<UIElement>
{
    private KitchenTheme theme = KitchenTheme.Global;

    public event Func<string, string, Task>? OptionChosen;

    private static Visibility Vis(bool condition) =>
        condition ? Visibility.Visible : Visibility.Collapsed;

    private static bool IsRejectOption(ChatPermissionOption option) =>
        ContainsAny($"{option.Id} {option.Label}", "reject", "deny", "decline", "cancel");

    private static bool IsAlwaysOption(ChatPermissionOption option) =>
        ContainsAny($"{option.Id} {option.Label}", "always");

    private static bool ContainsAny(string text, params string[] tokens) =>
        tokens.Any(token => text.Contains(token, StringComparison.OrdinalIgnoreCase));

    private Style? PermissionButtonStyle(ChatPermissionItem item, ChatPermissionOption option)
    {
        if (IsRejectOption(option) || IsAlwaysOption(option))
        {
            return null;
        }

        var accentCandidate = item.Options.FirstOrDefault(candidate =>
            !IsRejectOption(candidate) && !IsAlwaysOption(candidate));
        if (accentCandidate is null || accentCandidate.Id != option.Id)
        {
            return null;
        }

        return Microsoft.UI.Xaml.Application.Current?.Resources["AccentButtonStyle"] as Style;
    }

    private Task RequestOptionAsync(string requestId, string optionId) =>
        OptionChosen is { } chosen ? chosen(requestId, optionId) : Task.CompletedTask;
}
