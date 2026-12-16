using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Pages.Settings;

[QuickMarkup("""
    <root>
        <StackPanel Spacing=`KitchenMetrics.SectionGap` MaxWidth=`KitchenMetrics.ContentMaxWidth`>
            <PageHeading Title="Settings" />
            <LoadingState Label="Loading settings…" IsActive=`IsLoading`
                          Visibility=`Vis(IsLoading)` />
            <InlineError Message=`ErrorMessage ?? ""` Visibility=`Vis(ErrorMessage is not null)` />
            <Button Content="Retry" AutomationProperties.AutomationId="SettingsRetry"
                    HorizontalAlignment=Left Visibility=`Vis(ErrorMessage is not null)`
                    @Click+=`await RetryAsync()` />
            <StackPanel Spacing=`KitchenMetrics.SectionGap`
                        Visibility=`Vis(!IsLoading && ErrorMessage is null)`>
                <SectionHeading Title="Kitchen" />
                <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.ControlGap`>
                    <NumberBox Header="Bench warning limit" Minimum=1 Width=`KitchenMetrics.FormFieldWidth`
                               AutomationProperties.AutomationId="SettingsWarningLimit"
                               Value<=>`WarningLimitValue` />
                    <NumberBox Header="Bench maximum limit" Minimum=1 Width=`KitchenMetrics.FormFieldWidth`
                               AutomationProperties.AutomationId="SettingsMaxLimit"
                               Value<=>`MaxLimitValue` />
                </StackPanel>
                <TextBox Header="Bench root (optional)" PlaceholderText="~/.codekitchen/benches"
                         AutomationProperties.AutomationId="SettingsBenchRoot"
                         Text<=>`BenchRootValue` />
                <SectionHeading Title="Applications" />
                <TextBox Header="Editor command" PlaceholderText="code"
                         AutomationProperties.AutomationId="SettingsEditor"
                         Text<=>`EditorCommandValue` />
                <TextBox Header="Terminal command" PlaceholderText="Auto-detect or e.g. gnome-terminal"
                         AutomationProperties.AutomationId="SettingsTerminal"
                         Text<=>`TerminalCommandValue` />
                <InlineError Message=`SaveError ?? ""` Visibility=`Vis(SaveError is not null)` />
                <StatusLabel Label=`SaveSuccess ?? ""` Tone=`StatusTone.Success`
                             Icon=`Symbol.CheckMark` Visibility=`Vis(SaveSuccess is not null)` />
                <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.ControlGap`>
                    <Button Content="Save settings" AutomationProperties.AutomationId="SettingsSave"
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
public sealed partial class SettingsPage : IQuickMarkupComponent<UIElement>
{
    private SettingsState state = null!;
    private ToastsState toasts = null!;

    private bool IsLoading => state.IsLoading;
    private string? ErrorMessage => state.ErrorMessage;
    private bool IsSaving => state.IsSaving;
    private string? SaveError => state.SaveError;
    private string? SaveSuccess => state.SaveSuccess;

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

    private string BenchRootValue
    {
        get => state.BenchRoot;
        set => state.BenchRoot = value;
    }

    private string EditorCommandValue
    {
        get => state.EditorCommand ?? string.Empty;
        set => state.EditorCommand = value;
    }

    private string TerminalCommandValue
    {
        get => state.TerminalCommand ?? string.Empty;
        set => state.TerminalCommand = value;
    }

    private static Visibility Vis(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;

    [QuickMarkupConstructor]
    private void Ctor(SettingsState settingsState, ToastsState toastState)
    {
        state = settingsState;
        toasts = toastState;
        Init(settingsState, toastState);
    }

    public Task ActivateAsync(CancellationToken ct) => state.LoadAsync(ct);

    private Task RetryAsync() => state.LoadAsync(CancellationToken.None);

    private async Task SaveAsync()
    {
        if (await state.SaveAsync())
        {
            toasts.Add("Settings saved.");
        }
    }
}
