using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Pages;

[QuickMarkup("""
    <root>
        <StackPanel Spacing=`KitchenMetrics.SectionGap` MaxWidth=`KitchenMetrics.ContentMaxWidth`>
            <PageHeading Title="Kitchen setup"
                         Description="Choose the default branch and optional preparation script for this kitchen." />
            <TextBlock Text="Choose the default branch for orders and an optional preparation script. The script runs for every bench activation, so it must be idempotent and prefer incremental installs."
                       TextWrapping=Wrap Foreground=`theme.SecondaryText.Value` />
            <LoadingState Label="Loading kitchen setup…" IsActive=`IsLoading`
                          Visibility=`Vis(IsLoading)` />
            <InlineError Message=`ErrorMessage ?? ""` Visibility=`Vis(ErrorMessage is not null)` />
            <Button Content="Retry" AutomationProperties.AutomationId="SetupRetry"
                    HorizontalAlignment=Left Visibility=`Vis(ErrorMessage is not null)`
                    @Click+=`await RetryAsync()` />
            <StackPanel Spacing=`KitchenMetrics.SectionGap`
                        Visibility=`Vis(!IsLoading && ErrorMessage is null)`>
            <AutoSuggestBox Header="Default branch" PlaceholderText="Choose or type a branch"
                            AutomationProperties.AutomationId="SetupDefaultRef"
                            Text<=>`DefaultBaseRef`
                            ItemsSource=`BranchSuggestions`
                            TextChanged+=`OnDefaultRefTextChanged`
                            SuggestionChosen+=`OnDefaultRefSuggestionChosen` />
            <TextBlock Visibility=`Vis(SuggestedDefaultRef is not null && DefaultBaseRef.Length == 0)`
                       Text=`$"Suggested: {SuggestedDefaultRef}"` Foreground=`theme.SecondaryText.Value` />
            <TextBox Header="Setup script" AcceptsReturn=true TextWrapping=Wrap MinHeight=140
                     AutomationProperties.AutomationId="SetupScript"
                     Text<=>`SetupScript` />
            <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.ControlGap`>
                <NumberBox Header="Bench warning limit" Minimum=1 Width=`KitchenMetrics.FormFieldWidth`
                           AutomationProperties.AutomationId="SetupWarningLimit"
                           Value<=>`WarningLimitValue` />
                <NumberBox Header="Bench maximum limit" Minimum=1 Width=`KitchenMetrics.FormFieldWidth`
                           AutomationProperties.AutomationId="SetupMaxLimit"
                           Value<=>`MaxLimitValue` />
            </StackPanel>
            <TextBox Header="Bench root (optional)" PlaceholderText="~/.codekitchen/benches"
                     AutomationProperties.AutomationId="SetupBenchRoot"
                     Text<=>`BenchRoot` />
            <InlineError Message=`SaveError ?? ""` Visibility=`Vis(SaveError is not null)` />
            <StatusLabel Label=`SaveSuccess ?? ""` Tone=`StatusTone.Success`
                         Icon=`Symbol.CheckMark` Visibility=`Vis(SaveSuccess is not null)` />
            <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.ControlGap`>
                <Button Content="Save setup" AutomationProperties.AutomationId="SetupSave"
                        IsEnabled=`!IsSaving`
                        @Click+=`await SaveAsync()` />
                <ProgressRing IsActive=`IsSaving`
                              Width=`KitchenMetrics.ProgressIndicatorSize`
                              Height=`KitchenMetrics.ProgressIndicatorSize` />
            </StackPanel>
            </StackPanel>
        </StackPanel>
    </root>
    """)]
public sealed partial class KitchenSetupPage : IQuickMarkupComponent<UIElement>
{
    private KitchenSetupState state = null!;
    private ToastsState toasts = null!;
    private KitchenTheme theme = KitchenTheme.Global;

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
    private bool IsLoading => state.IsLoading;
    private string? ErrorMessage => state.ErrorMessage;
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
    public event Func<KitchenRouteRequest, Task>? NavigationRequested;

    [QuickMarkupConstructor]
    private void Ctor(KitchenSetupState setupState, ToastsState toastState)
    {
        state = setupState;
        toasts = toastState;
        Init(setupState, toastState);
    }

    public Task ActivateAsync(CancellationToken ct) => state.LoadAsync(ct);

    private Task RetryAsync() => state.LoadAsync(CancellationToken.None);

    private async Task SaveAsync()
    {
        if (await state.SaveAsync())
        {
            toasts.Add("Kitchen setup saved.");
            await RequestNavigationAsync(KitchenPage.Board, null);
        }
    }

    private Task RequestNavigationAsync(KitchenPage page, long? orderNumber) =>
        NavigationRequested is { } navigate
            ? navigate(new KitchenRouteRequest(page, orderNumber))
            : Task.CompletedTask;
}
