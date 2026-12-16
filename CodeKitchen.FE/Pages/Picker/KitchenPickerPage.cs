using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Pages;

[QuickMarkup("""
    <root>
        <ScrollViewer>
            <StackPanel Spacing=`KitchenMetrics.LargeSectionGap` MaxWidth=`KitchenMetrics.ContentMaxWidth`
                        Margin=`new Thickness(KitchenMetrics.PageInset,48,KitchenMetrics.PageInset,KitchenMetrics.PageInset)`
                        HorizontalAlignment=Center>
                <StackPanel HorizontalAlignment=Center>
                    <PageHeading Title="Welcome to CodeKitchen"
                                 Description="Open a local Git repository to manage its orders and benches." />
                </StackPanel>
                <Button HorizontalAlignment=Stretch HorizontalContentAlignment=Stretch
                        Padding=`new Thickness(16,14,16,14)` IsEnabled=`!IsOpening`
                        AutomationProperties.AutomationId="PickerChooseFolder"
                        @Click+=`await ChooseFolderAsync()`>
                    <Grid ColumnSpacing=`KitchenMetrics.ControlGap` ColumnDefinitions=<>
                        <ColumnDefinition Width=Auto />
                        <ColumnDefinition />
                    </>>
                        <SymbolIcon Symbol=Folder VerticalAlignment=Center />
                        <StackPanel Grid.Column=1 Spacing=`KitchenMetrics.InlineGap` VerticalAlignment=Center>
                            <TextBlock Text="Choose repository folder" FontSize=16
                                       FontWeight=`FontWeights.SemiBold` />
                            <TextBlock Text="Browse to a repository on this computer"
                                       Foreground=`theme.SecondaryText.Value` />
                        </StackPanel>
                    </Grid>
                </Button>
                <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.CompactGap`>
                    <ProgressRing IsActive=`IsOpening`
                                  Width=`KitchenMetrics.ProgressIndicatorSize`
                                  Height=`KitchenMetrics.ProgressIndicatorSize` />
                    <TextBlock Visibility=`Vis(IsOpening)` Text="Opening repository…" VerticalAlignment=Center />
                </StackPanel>
                <StatusLabel Label=`OpenNotice ?? ""` Tone=`StatusTone.Success` Icon=`Symbol.CheckMark`
                             Visibility=`Vis(OpenNotice is not null)` />
                <InlineError Message=`OpenError ?? ""` Visibility=`Vis(OpenError is not null)` />
                <StackPanel Spacing=`KitchenMetrics.CompactGap`>
                    <SectionHeading Title="Recent repositories" />
                    <LoadingState Label="Loading recent repositories…" IsActive=`IsLoading`
                                  Visibility=`Vis(IsLoading)` />
                    <InlineError Message=`ErrorMessage ?? ""` Visibility=`Vis(ErrorMessage is not null)` />
                    <Button Content="Retry" AutomationProperties.AutomationId="PickerRetry"
                            HorizontalAlignment=Left Visibility=`Vis(ErrorMessage is not null)`
                            @Click+=`await RetryRecentAsync()` />
                    if (`Recents.Count == 0 && !IsLoading && ErrorMessage is null`)
                    {
                        <EmptyState Title="No recent repositories"
                                    Message="Repositories you open will appear here." />
                    }
                    <StackPanel Spacing=`KitchenMetrics.CompactGap`>
                        foreach (var recent in `Recents`) {
                            <Button HorizontalAlignment=Stretch HorizontalContentAlignment=Stretch
                                    IsEnabled=`!IsOpening`
                                    AutomationProperties.AutomationId=`$"PickerRecent_{recent.Id}"`
                                    @Click+=`await OpenRecentAsync(recent)`>
                                <Grid ColumnSpacing=`KitchenMetrics.ControlGap` ColumnDefinitions=<>
                                    <ColumnDefinition Width=Auto />
                                    <ColumnDefinition />
                                </>>
                                    <SymbolIcon Symbol=Folder VerticalAlignment=Center />
                                    <StackPanel Grid.Column=1 Spacing=`KitchenMetrics.InlineGap` VerticalAlignment=Center>
                                        <TextBlock Text=`recent.Name` FontWeight=`FontWeights.SemiBold` />
                                        <TextBlock Text=`recent.RepositoryRoot`
                                                   Foreground=`theme.SecondaryText.Value`
                                                   TextTrimming=CharacterEllipsis />
                                    </StackPanel>
                                </Grid>
                            </Button>
                        }
                    </StackPanel>
                </StackPanel>
            </StackPanel>
        </ScrollViewer>
    </root>
    """)]
public sealed partial class KitchenPickerPage : IQuickMarkupComponent<UIElement>
{
    private KitchenPickerState state = null!;
    private WindowFolderPickerService folderPicker = null!;
    private KitchenTheme theme = KitchenTheme.Global;

    private bool IsOpening => state.IsOpening;

    private bool IsLoading => state.IsLoading;

    private string? OpenError => state.OpenError;

    private string? OpenNotice => state.OpenNotice;

    private string? ErrorMessage => state.ErrorMessage;

    private IReadOnlyList<RecentKitchen> Recents => state.Recents;

    private static Visibility Vis(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;

    [QuickMarkupConstructor]
    private void Ctor(KitchenPickerState pickerState, WindowFolderPickerService picker)
    {
        state = pickerState;
        folderPicker = picker;
        Init(pickerState, picker);
    }

    public Task ActivateAsync(CancellationToken ct) => state.LoadRecentAsync(ct);

    private Task RetryRecentAsync() => state.LoadRecentAsync(CancellationToken.None);

    private async Task ChooseFolderAsync()
    {
        try
        {
            var folder = await folderPicker.PickRepositoryFolderAsync();
            if (folder is not null)
            {
                await state.OpenFolderAsync(folder);
            }
        }
        catch (Exception ex)
        {
            state.OpenError = ex.Message;
        }
    }

    private async Task OpenRecentAsync(RecentKitchen recent)
    {
        await state.OpenFolderAsync(recent.RepositoryRoot);
    }
}
