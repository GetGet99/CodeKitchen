using CodeKitchen.FE;
using CodeKitchen.FE.Features.Benches.Forms;
using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Pages.Benches;

[QuickMarkup("""
    <root>
        <Grid>
            <StackPanel Spacing=`KitchenMetrics.SectionGap`>
                <PageHeading Title="Benches" Description="Health, capacity, and ownership for this kitchen." />
                <InlineError Message=`ErrorMessage ?? ""` Visibility=`Vis(ErrorMessage is not null)` />
                <Button Content="Retry" AutomationProperties.AutomationId="BenchesRetry"
                        HorizontalAlignment=Left Visibility=`Vis(ErrorMessage is not null)`
                        @Click+=`await RetryAsync()` />
                <LoadingState Label="Loading benches…" IsActive=`IsLoading`
                              Visibility=`Vis(IsLoading)` />
                if (`Capacity is not null`) {
                    <CapacitySummary Capacity=`Capacity!` />
                }
                if (`RemovalResults.Count > 0`) {
                    <StackPanel Spacing=`KitchenMetrics.InlineGap`
                                AutomationProperties.Name="Unused bench removal results">
                        <SectionHeading Title="Unused bench removal results" />
                        foreach (BenchRemovalResult result in `RemovalResults`; `result.BenchNumber`) {
                            <StatusLabel Label=`RemovalText(result)` Tone=`RemovalTone(result)`
                                         Icon=`result.Removed ? Symbol.CheckMark : Symbol.Cancel` />
                        }
                    </StackPanel>
                }
                <InlineError Message=`ActionError ?? ""` Visibility=`Vis(ActionError is not null)` />
                <EmptyState Title="No benches yet" Message="A bench is created when an order starts."
                            Visibility=`Vis(Benches.Count == 0 && !IsLoading && ErrorMessage is null)` />
                <StackPanel Spacing=`KitchenMetrics.CompactGap`>
                    foreach (BenchInfo bench in `Benches`; `bench.Number`) {
                        <BenchRow Bench=`bench`
                                  OpenOrderRequested+=`OpenOrderAsync`
                                  RecheckRequested+=`RecheckAsync`
                                  WorkspaceRequested+=`OpenWorkspaceAsync`
                                  RemoveRequested+=`RequestRemovalAsync`
                                  ReleaseOwnershipRequested+=`RequestReleaseAsync` />
                    }
                </StackPanel>
                <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.ControlGap`
                            VerticalAlignment=Center>
                    <Button Content="Remove unused benches" AutomationProperties.AutomationId="RemoveUnused"
                            IsEnabled=`!IsRemovingAll`
                            @Click+=`await RemoveUnusedAsync()` />
                    <ProgressRing IsActive=`IsRemovingAll`
                                  Width=`KitchenMetrics.ProgressIndicatorSize`
                                  Height=`KitchenMetrics.ProgressIndicatorSize`
                                  AutomationProperties.Name="Removing unused benches" />
                </StackPanel>
            </StackPanel>
        </Grid>
    </root>
    """)]
public sealed partial class BenchesPage : IQuickMarkupComponent<UIElement>
{
    private BenchesState state = null!;
    private WindowDialogService dialogs = null!;
    private ToastsState toasts = null!;

    private bool IsLoading => state.IsLoading;
    private string? ErrorMessage => state.ErrorMessage;
    private bool IsRemovingAll => state.IsRemovingAll;
    private IReadOnlyList<BenchRemovalResult> RemovalResults => state.RemovalResults;
    private string? ActionError => state.ActionError;
    private IReadOnlyList<BenchInfo> Benches => state.Benches;
    private KitchenCapacity? Capacity => state.Capacity;

    private static Visibility Vis(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;

    private static string RemovalText(BenchRemovalResult result) =>
        result.Removed
            ? $"Bench {result.BenchNumber:D2} removed."
            : $"Bench {result.BenchNumber:D2}: {KitchenErrorFormatter.Format(result.Error!)}";

    private static StatusTone RemovalTone(BenchRemovalResult result) =>
        result.Removed ? StatusTone.Success : StatusTone.Critical;
    public event Func<KitchenRouteRequest, Task>? NavigationRequested;

    [QuickMarkupConstructor]
    private void Ctor(BenchesState benchesState, WindowDialogService windowDialogs, ToastsState toastState)
    {
        state = benchesState;
        dialogs = windowDialogs;
        toasts = toastState;
        Init(benchesState, windowDialogs, toastState);
    }

    public async Task ActivateAsync(CancellationToken ct)
    {
        await state.LoadAsync(ct);
    }

    private Task RetryAsync() => state.LoadAsync(CancellationToken.None);

    private Task OpenOrderAsync(long number) => RequestNavigationAsync(KitchenPage.Order, number);

    private Task RequestNavigationAsync(KitchenPage page, long? orderNumber) =>
        NavigationRequested is { } navigate
            ? navigate(new KitchenRouteRequest(page, orderNumber))
            : Task.CompletedTask;

    private async Task RecheckAsync(long number)
    {
        await state.RecheckAsync(number);
    }

    private Task OpenWorkspaceAsync(BenchRef bench, WorkspaceTarget target) =>
        state.OpenBenchAsync(bench, target);

    private async Task RequestRemovalAsync(BenchInfo bench)
    {
        var removed = await state.RemoveWithConfirmationAsync(bench, prompt => ConfirmRemovalAsync(prompt));
        if (removed)
        {
            toasts.Add($"Bench {bench.Number:D2} removed.");
        }
    }

    private async Task<bool> ConfirmRemovalAsync(BenchRemovalPrompt prompt)
    {
        var form = new BenchRemovalForm(prompt);
        var dialog = new ContentDialog
        {
            Title = prompt.Title,
            Content = form.MarkupNode,
            PrimaryButtonText = prompt.PrimaryText,
            SecondaryButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Secondary
        };
        AutomationProperties.SetAutomationId(dialog, $"BenchDeleteDialog_{prompt.BenchNumber}");
        try
        {
            return await dialogs.ShowAsync(dialog) == ContentDialogResult.Primary;
        }
        finally
        {
            form.DisposeEffects();
        }
    }

    private async Task RequestReleaseAsync(long number)
    {
        var dialog = new ContentDialog
        {
            Title = "Release ownership",
            Content = new TextBlock
            {
                Text = $"Stop managing bench {number:D2}? The directory stays on disk.",
                TextWrapping = TextWrapping.Wrap
            },
            PrimaryButtonText = "Release ownership",
            SecondaryButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Secondary
        };
        if (await dialogs.ShowAsync(dialog) == ContentDialogResult.Primary)
        {
            if (await state.ReleaseOwnershipAsync(number))
            {
                toasts.Add($"Bench {number:D2} released.");
            }
        }
    }

    private async Task RemoveUnusedAsync()
    {
        await state.RemoveUnusedAsync();
    }
}
