using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Pages.Board;

[QuickMarkup("""
    <StackPanel Spacing=12>
        <TextBox Header="Title" PlaceholderText="What needs cooking?"
                 AutomationProperties.AutomationId="CreateTitle"
                 Text<=>`NewOrderTitle` />
        <CheckBox Content="Give this order a bench now" IsChecked<=>`CreateWithBench` />
        <TextBlock Visibility=`Vis(CreateError is not null)` Text=`CreateError` Foreground=`errorBrush` />
    </StackPanel>
    """)]
public sealed partial class CreateOrderDialogContent : IQuickMarkupComponent<UIElement>
{
    private OrderBoardState board = null!;

    private Brush errorBrush => (Brush)global::Microsoft.UI.Xaml.Application.Current.Resources["SystemFillColorCriticalBrush"];

    private string NewOrderTitle
    {
        get => board.NewOrderTitle;
        set
        {
            board.NewOrderTitle = value;
            if (!string.IsNullOrWhiteSpace(value))
            {
                board.CreateError = null;
            }
        }
    }

    private bool? CreateWithBench
    {
        get => board.CreateWithBench;
        set => board.CreateWithBench = value ?? false;
    }

    private string? CreateError => board.CreateError;

    private static Visibility Vis(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;

    [QuickMarkupConstructor]
    private void Ctor(OrderBoardState boardState)
    {
        board = boardState;
        Init(boardState);
    }
}
