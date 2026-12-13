using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Pages;

[QuickMarkup("""
    <root>
        <StackPanel Spacing=16 MaxWidth=720 @Loaded+=`await LoadOnceAsync()`>
            <TextBlock Text="Kitchen setup" FontSize=28 FontWeight=`FontWeights.SemiBold` />
            <TextBlock Text="Choose the default branch for orders and an optional preparation script. The script runs for every bench activation, so it must be idempotent and prefer incremental installs." TextWrapping=Wrap />
            <AutoSuggestBox Header="Default branch" PlaceholderText="Choose or type a branch"
                            AutomationProperties.AutomationId="SetupDefaultRef"
                            Text<=>`DefaultBaseRef`
                            ItemsSource=`BranchSuggestions`
                            TextChanged+=`OnDefaultRefTextChanged`
                            SuggestionChosen+=`OnDefaultRefSuggestionChosen` />
            <TextBlock Visibility=`Vis(SuggestedDefaultRef is not null && DefaultBaseRef.Length == 0)` Text=`$"Suggested: {SuggestedDefaultRef}"` Opacity=0.7 />
            <TextBox Header="Setup script" AcceptsReturn=true TextWrapping=Wrap MinHeight=140
                     AutomationProperties.AutomationId="SetupScript"
                     Text<=>`SetupScript` />
            <StackPanel Orientation=Horizontal Spacing=12>
                <NumberBox Header="Bench warning limit" Minimum=1 Width=220
                           AutomationProperties.AutomationId="SetupWarningLimit"
                           Value<=>`WarningLimitValue` />
                <NumberBox Header="Bench maximum limit" Minimum=1 Width=220
                           AutomationProperties.AutomationId="SetupMaxLimit"
                           Value<=>`MaxLimitValue` />
            </StackPanel>
            <TextBox Header="Bench root (optional)" PlaceholderText="~/.codekitchen/benches"
                     AutomationProperties.AutomationId="SetupBenchRoot"
                     Text<=>`BenchRoot` />
            <TextBlock Visibility=`Vis(SaveError is not null)` Text=`SaveError` Foreground=`errorBrush` />
            <TextBlock Visibility=`Vis(SaveSuccess is not null)` Text=`SaveSuccess` Foreground=`successBrush` />
            <StackPanel Orientation=Horizontal Spacing=8>
                <Button Content="Save setup" AutomationProperties.AutomationId="SetupSave"
                        IsEnabled=`!IsSaving`
                        @Click+=`await SaveAsync()` />
                <ProgressRing IsActive=`IsSaving` Width=20 Height=20 />
            </StackPanel>
        </StackPanel>
    </root>
    """)]
public sealed partial class KitchenSetupPage : IQuickMarkupComponent<UIElement>
{
    private KitchenSetupState state = null!;
    private bool _hasLoaded;

    private Brush errorBrush => (Brush)global::Microsoft.UI.Xaml.Application.Current.Resources["SystemFillColorCriticalBrush"];
    private Brush successBrush => (Brush)global::Microsoft.UI.Xaml.Application.Current.Resources["SystemFillColorSuccessBrush"];

    private string DefaultBaseRef
    {
        get => state.DefaultBaseRef;
        set => state.DefaultBaseRef = value;
    }

    private string SetupScript
    {
        get => state.SetupScript;
        set => state.SetupScript = value;
    }

    private string BenchRoot
    {
        get => state.BenchRoot;
        set => state.BenchRoot = value;
    }

    private bool IsSaving => state.IsSaving;
    private string? SaveError => state.SaveError;
    private string? SaveSuccess => state.SaveSuccess;
    private string? SuggestedDefaultRef => state.SuggestedDefaultRef;
    private IReadOnlyList<string> BranchSuggestions =>
        state.LocalBranches
            .Concat(state.RemoteBranches.Select(remote => remote.FullName))
            .Distinct(StringComparer.Ordinal)
            .OrderBy(branch => branch, StringComparer.OrdinalIgnoreCase)
            .ToList();

    private double WarningLimitValue
    {
        get => double.TryParse(state.BenchWarningLimit, out var value) ? value : 15;
        set => state.BenchWarningLimit = value.ToString();
    }

    private double MaxLimitValue
    {
        get => double.TryParse(state.BenchMaxLimit, out var value) ? value : 20;
        set => state.BenchMaxLimit = value.ToString();
    }

    private void OnDefaultRefTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs e)
    {
        if (e.Reason != AutoSuggestionBoxTextChangeReason.UserInput)
        {
            return;
        }

        var query = sender.Text;
        sender.ItemsSource = string.IsNullOrWhiteSpace(query)
            ? BranchSuggestions
            : BranchSuggestions
                .Where(branch => branch.Contains(query, StringComparison.OrdinalIgnoreCase))
                .ToList();
    }

    private void OnDefaultRefSuggestionChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs e)
    {
        if (e.SelectedItem is string selected)
        {
            sender.Text = selected;
            state.DefaultBaseRef = selected;
        }
    }

    private static Visibility Vis(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;

    [QuickMarkupConstructor]
    private void Ctor(KitchenSetupState setupState)
    {
        state = setupState;
        Init(setupState);
    }

    private async Task LoadAsync()
    {
        await state.LoadAsync(CancellationToken.None);
    }

    private async Task LoadOnceAsync()
    {
        if (_hasLoaded)
        {
            return;
        }

        _hasLoaded = true;
        await LoadAsync();
    }

    private async Task SaveAsync()
    {
        await state.SaveAsync();
    }
}
