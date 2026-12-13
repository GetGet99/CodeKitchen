namespace CodeKitchen.FE.Pages;

[QuickMarkup("""
    <root>
        <Border Background=`dialogBrush` CornerRadius=8 Padding=24 MinWidth=420 Margin=24>
            <StackPanel Spacing=12>
                <TextBlock Text=`Title` FontSize=20 FontWeight=`FontWeights.SemiBold` />
                <TextBlock Text=`Message` TextWrapping=Wrap />
                <StackPanel Orientation=Horizontal Spacing=8 HorizontalAlignment=Right>
                    <Button Content="Cancel" AutomationProperties.AutomationId="ConfirmDialogCancel"
                            @Click+=`CancelRequested?.Invoke()` />
                    <Button Content=`ConfirmText` AutomationProperties.AutomationId="ConfirmDialogConfirm"
                            @Click+=`await ConfirmAsync()` />
                </StackPanel>
            </StackPanel>
        </Border>
    </root>
    """)]
public sealed partial class ConfirmDialog : IQuickMarkupComponent<UIElement>
{
    private string Title = "";
    private string Message = "";
    private string ConfirmText = "OK";

    private Brush dialogBrush => (Brush)global::Microsoft.UI.Xaml.Application.Current.Resources["SolidBackgroundFillColorSecondaryBrush"];

    public event Func<Task>? ConfirmRequested;
    public event Action? CancelRequested;

    [QuickMarkupConstructor]
    private void Ctor(string title, string message, string confirmText)
    {
        Title = title;
        Message = message;
        ConfirmText = confirmText;
        Init(title, message, confirmText);
    }

    private async Task ConfirmAsync()
    {
        if (ConfirmRequested is { } requested)
        {
            await requested();
        }
    }
}
