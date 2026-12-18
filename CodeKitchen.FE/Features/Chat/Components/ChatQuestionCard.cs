using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Features.Chat.Components;

[QuickMarkup("""
    required ChatQuestionItem Item;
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
                    <SymbolGlyph Symbol=`Symbol.Help` FontSize=`KitchenMetrics.CompactIconSize`
                                 Foreground=`theme.Attention.Value!` VerticalAlignment=Center />
                    <TextBlock Grid.Column=1 Text=`Item.Title` FontWeight=`FontWeights.SemiBold`
                               TextWrapping=Wrap />
                </Grid>
                if (`Item.State == ChatRequestState.Resolved`) {
                    foreach (var field in `Item.Fields`; `field.Id`) {
                        <StackPanel Spacing=`KitchenMetrics.InlineGap`>
                            <TextBlock Text=`field.Prompt` TextWrapping=Wrap />
                            <TextBlock Text=`ResolvedAnswerText(Item, field.Id)` TextWrapping=Wrap
                                       Foreground=`theme.SecondaryText.Value`
                                       AutomationProperties.AutomationId=`$"ChatQuestionResolved_{Item.Id}_{field.Id}"` />
                        </StackPanel>
                    }
                } else if (`!CanRespond`) {
                    <TextBlock Text="This client cannot answer this question." TextWrapping=Wrap />
                } else {
                    foreach (var field in `Item.Fields`; `field.Id`) {
                        <StackPanel Spacing=`KitchenMetrics.InlineGap`>
                            <TextBlock Text=`field.Prompt` TextWrapping=Wrap />
                            <StackPanel Spacing=`KitchenMetrics.InlineGap`>
                                foreach (var option in `field.Options`; `option`) {
                                    if (`field.AllowMultiple`) {
                                        <CheckBox Content=`option`
                                                  IsChecked=`IsSelected(Item, field.Id, option)`
                                                  IsEnabled=`Item.State != ChatRequestState.Submitting`
                                                  MinWidth=0
                                                  AutomationProperties.AutomationId=`$"ChatQuestion_{Item.Id}_{field.Id}_{option}"`
                                                  AutomationProperties.Name=`$"{field.Prompt}: {option}"`
                                                  @Click+=`await RequestToggleAsync(Item.Id, field.Id, option)` />
                                    } else {
                                        <RadioButton Content=`option`
                                                     GroupName=`$"ChatQuestion_{Item.Id}_{field.Id}"`
                                                     IsChecked=`IsSelected(Item, field.Id, option)`
                                                     IsEnabled=`Item.State != ChatRequestState.Submitting`
                                                     AutomationProperties.AutomationId=`$"ChatQuestion_{Item.Id}_{field.Id}_{option}"`
                                                     AutomationProperties.Name=`$"{field.Prompt}: {option}"`
                                                     @Click+=`await RequestToggleAsync(Item.Id, field.Id, option)` />
                                    }
                                }
                            </StackPanel>
                        </StackPanel>
                    }
                    <Button Content="Submit answers"
                            AutomationProperties.AutomationId=`$"ChatQuestionSubmit_{Item.Id}"`
                            HorizontalAlignment=Left
                            IsEnabled=`CanSubmit(Item) && Item.State != ChatRequestState.Submitting`
                            @Click+=`await RequestSubmitAsync(Item.Id)` />
                    if (`!CanSubmit(Item)`) {
                        <TextBlock Text="Answer every question to continue."
                                   Foreground=`theme.SecondaryText.Value` TextWrapping=Wrap />
                    }
                    if (`Item.State == ChatRequestState.Submitting`) {
                        <TextBlock Text="Sending…" Foreground=`theme.SecondaryText.Value` />
                    }
                }
                if (`Item.ErrorText is not null`) {
                    <TextBlock Text=`Item.ErrorText` Foreground=`theme.Critical.Value` TextWrapping=Wrap
                               AutomationProperties.AutomationId=`$"ChatQuestionError_{Item.Id}"` />
                }
            </StackPanel>
        </Border>
    </root>
    """)]
public sealed partial class ChatQuestionCard : IQuickMarkupComponent<UIElement>
{
    private KitchenTheme theme = KitchenTheme.Global;

    public event Func<string, string, string, Task>? OptionToggled;

    public event Func<string, Task>? SubmitRequested;

    private static bool IsSelected(ChatQuestionItem item, string fieldId, string option) =>
        item.Selections.TryGetValue(fieldId, out var selected)
        && selected.Contains(option, StringComparer.Ordinal);

    private static bool CanSubmit(ChatQuestionItem item) =>
        item.Fields.Count > 0
        && item.Fields.All(field =>
            item.Selections.TryGetValue(field.Id, out var selected) && selected.Count > 0);

    private static string ResolvedAnswerText(ChatQuestionItem item, string fieldId) =>
        item.ResolvedAnswers is not null
        && item.ResolvedAnswers.TryGetValue(fieldId, out var answers)
            ? string.Join(", ", answers)
            : "No answer recorded";

    private Task RequestToggleAsync(string requestId, string fieldId, string option) =>
        OptionToggled is { } toggled ? toggled(requestId, fieldId, option) : Task.CompletedTask;

    private Task RequestSubmitAsync(string requestId) =>
        SubmitRequested is { } submit ? submit(requestId) : Task.CompletedTask;
}
