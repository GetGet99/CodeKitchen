namespace CodeKitchen.FE.Pages;

[QuickMarkup("""
    <root>
        <StackPanel HorizontalAlignment=Center VerticalAlignment=Center Spacing=8>
            <TextBlock Text=`Message` Opacity=0.6 />
        </StackPanel>
    </root>
    """)]
public sealed partial class EmptyState : IQuickMarkupComponent<UIElement>
{
    private string Message = "Nothing here yet.";

    [QuickMarkupConstructor]
    private void Ctor(string message)
    {
        Message = message;
        Init(message);
    }
}
