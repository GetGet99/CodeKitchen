using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Pages.Board;

[QuickMarkup("""
    <ComboBox Header="Base branch" PlaceholderText="Select base branch"
              AutomationProperties.AutomationId="StartBaseRef"
              ItemsSource=`BaseRefOptions`
              SelectedItem=`StartBaseRef`
              SelectionChanged+=`OnStartRefChanged` />
    """)]
public sealed partial class StartOrderDialogContent : IQuickMarkupComponent<UIElement>
{
    private OrderBoardState board = null!;

    private string StartBaseRef
    {
        get => board.StartBaseRef;
        set => board.StartBaseRef = value;
    }

    private IReadOnlyList<string> BaseRefOptions
    {
        get
        {
            var local = board.StartLocalBranches.ToList();
            local.AddRange(board.StartRemoteBranches.Select(remote => remote.FullName));
            return local.Distinct().OrderBy(name => name).ToList();
        }
    }

    [QuickMarkupConstructor]
    private void Ctor(OrderBoardState boardState)
    {
        board = boardState;
        Init(boardState);
    }

    private void OnStartRefChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is ComboBox { SelectedItem: string selected })
        {
            board.StartBaseRef = selected;
        }
    }
}
