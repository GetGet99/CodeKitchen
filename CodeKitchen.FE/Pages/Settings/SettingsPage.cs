using CodeKitchen.FE.State;

namespace CodeKitchen.FE.Pages.Settings;

[QuickMarkup("""
    <root>
        <StackPanel Spacing=16 MaxWidth=720 @Loaded+=`await LoadOnceAsync()`>
            <TextBlock Text="Settings" FontSize=28 FontWeight=`FontWeights.SemiBold` />
            <ProgressRing Visibility=`Vis(IsLoading)` IsActive=true />
            <TextBlock Visibility=`Vis(ErrorMessage is not null)` Text=`ErrorMessage` Foreground=`errorBrush` />
            <TextBlock Text="Kitchen" FontWeight=`FontWeights.SemiBold` />
            <StackPanel Orientation=Horizontal Spacing=12>
                <NumberBox Header="Bench warning limit" Minimum=1 Width=220
                           AutomationProperties.AutomationId="SettingsWarningLimit"
                           Value<=>`WarningLimitValue` />
                <NumberBox Header="Bench maximum limit" Minimum=1 Width=220
                           AutomationProperties.AutomationId="SettingsMaxLimit"
                           Value<=>`MaxLimitValue` />
            </StackPanel>
            <TextBox Header="Bench root (optional)" PlaceholderText="~/.codekitchen/benches"
                     AutomationProperties.AutomationId="SettingsBenchRoot"
                     Text<=>`BenchRootValue` />
            <TextBlock Text="Applications" FontWeight=`FontWeights.SemiBold` />
            <TextBox Header="Editor command" PlaceholderText="code"
                     AutomationProperties.AutomationId="SettingsEditor"
                     Text<=>`EditorCommandValue` />
            <TextBox Header="Terminal command" PlaceholderText="Auto-detect or e.g. gnome-terminal"
                     AutomationProperties.AutomationId="SettingsTerminal"
                     Text<=>`TerminalCommandValue` />
            <TextBlock Visibility=`Vis(SaveError is not null)` Text=`SaveError` Foreground=`errorBrush` />
            <TextBlock Visibility=`Vis(SaveSuccess is not null)` Text=`SaveSuccess` Foreground=`successBrush` />
            <StackPanel Orientation=Horizontal Spacing=8>
                <Button Content="Save settings" AutomationProperties.AutomationId="SettingsSave"
                        IsEnabled=`!IsSaving`
                        @Click+=`await SaveAsync()` />
                <ProgressRing IsActive=`IsSaving` Width=20 Height=20 />
            </StackPanel>
        </StackPanel>
    </root>
    """)]
public sealed partial class SettingsPage : IQuickMarkupComponent<UIElement>
{
    private SettingsState state = null!;
    private bool _hasLoaded;

    private Brush errorBrush => (Brush)global::Microsoft.UI.Xaml.Application.Current.Resources["SystemFillColorCriticalBrush"];
    private Brush successBrush => (Brush)global::Microsoft.UI.Xaml.Application.Current.Resources["SystemFillColorSuccessBrush"];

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
        get => state.EditorCommand;
        set => state.EditorCommand = value;
    }

    private string TerminalCommandValue
    {
        get => state.TerminalCommand;
        set => state.TerminalCommand = value;
    }

    private static Visibility Vis(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;

    [QuickMarkupConstructor]
    private void Ctor(SettingsState settingsState)
    {
        state = settingsState;
        Init(settingsState);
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
