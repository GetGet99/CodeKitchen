using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Features.Chat.Components;

[QuickMarkup("""
    required ChatQuestionView Question;
    required bool CanRespond;
    <root>
        <StackPanel Spacing=`KitchenMetrics.CompactGap`
                    MaxWidth=`KitchenMetrics.ContentMaxWidth`
                    HorizontalAlignment=Left>
            <TextBlock Text=`Question.Request.Title` FontWeight=`FontWeights.SemiBold` />
            if (`CanRespond`) {
                foreach (var field in `Question.Request.Fields`; `field.Id`) {
                    <StackPanel Spacing=`KitchenMetrics.InlineGap`>
                        <TextBlock Text=`field.Prompt` TextWrapping=Wrap />
                        <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.CompactGap`>
                            foreach (var option in `field.Options`; `option`) {
                                <Button Content=`QuestionOptionText(Question, field.Id, option)`
                                        AutomationProperties.AutomationId=`$"ChatQuestion_{Question.Request.RequestId}_{field.Id}_{option}"`
                                        @Click+=`await RequestToggleAsync(Question.Request, field.Id, option)` />
                            }
                        </StackPanel>
                    </StackPanel>
                }
                <Button Content="Submit answers"
                        AutomationProperties.AutomationId=`$"ChatQuestionSubmit_{Question.Request.RequestId}"`
                        @Click+=`await RequestSubmitAsync(Question.Request)` />
            } else {
                <TextBlock Text="This client cannot answer this question."
                           TextWrapping=Wrap />
            }
        </StackPanel>
    </root>
    """)]
public sealed partial class ChatQuestionCard : IQuickMarkupComponent<UIElement>
{
    public event Func<ChatQuestionRequest, string, string, Task>? OptionToggled;
    public event Func<ChatQuestionRequest, Task>? SubmitRequested;

    private static string QuestionOptionText(ChatQuestionView question, string fieldId, string option)
    {
        var selected = question.Answers.TryGetValue(fieldId, out var answers)
            && answers.Contains(option, StringComparer.Ordinal);
        return selected ? $"✓ {option}" : option;
    }

    private Task RequestToggleAsync(ChatQuestionRequest request, string fieldId, string option) =>
        OptionToggled is { } toggled ? toggled(request, fieldId, option) : Task.CompletedTask;

    private Task RequestSubmitAsync(ChatQuestionRequest request) =>
        SubmitRequested is { } submit ? submit(request) : Task.CompletedTask;
}
