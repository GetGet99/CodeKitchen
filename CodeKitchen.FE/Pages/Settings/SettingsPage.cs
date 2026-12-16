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
                <SectionHeading Title="Agent Profiles" />
                <TextBlock Text="Profiles are shared across kitchens. Enter one argument per line; arguments are passed directly to the executable."
                           TextWrapping=Wrap />
                if (`AgentProfiles.Count == 0`) {
                    <TextBlock Text="No local agents are configured." />
                }
                foreach (var agent in `AgentProfiles`; `agent.Id`) {
                    <Border Padding=`KitchenMetrics.CardInsets`
                            BorderBrush=`KitchenTheme.Global.InformationStroke.Value`
                            BorderThickness=1
                            CornerRadius=`KitchenMetrics.InformationCornerRadius`>
                        <StackPanel Spacing=`KitchenMetrics.InlineGap`>
                            <TextBlock Text=`agent.DisplayName` FontWeight=`FontWeights.SemiBold` />
                            <TextBlock Text=`agent.ExecutablePath` TextWrapping=Wrap />
                            <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.ControlGap`>
                                <Button Content="Edit" AutomationProperties.AutomationId=`$"SettingsAgentEdit_{agent.Id}"`
                                        @Click+=`state.EditAgentProfile(agent)` />
                                <Button Content="Remove" AutomationProperties.AutomationId=`$"SettingsAgentRemove_{agent.Id}"`
                                        @Click+=`await RemoveAgentProfileAsync(agent)` />
                            </StackPanel>
                        </StackPanel>
                    </Border>
                }
                <SectionHeading Title=`SelectedAgentProfileId.Length == 0 ? "Add agent profile" : "Edit agent profile"` />
                <TextBox Header="Display name" PlaceholderText="Local agent"
                         AutomationProperties.AutomationId="SettingsAgentName"
                         Text<=>`AgentProfileNameValue` />
                <TextBox Header="Executable path" PlaceholderText="/path/to/agent"
                         AutomationProperties.AutomationId="SettingsAgentExecutable"
                         Text<=>`AgentExecutablePathValue` />
                <TextBox Header="Arguments (one per line)" AcceptsReturn=true MinHeight=96
                         AutomationProperties.AutomationId="SettingsAgentArguments"
                         Text<=>`AgentArgumentsValue` />
                <InlineError Message=`AgentProfileError ?? ""`
                             Visibility=`Vis(AgentProfileError is not null)` />
                <StackPanel Orientation=Horizontal Spacing=`KitchenMetrics.ControlGap`>
                    <Button Content=`SelectedAgentProfileId.Length == 0 ? "Add profile" : "Save profile"`
                            AutomationProperties.AutomationId="SettingsAgentSave"
                            IsEnabled=`!IsSavingAgentProfile`
                            @Click+=`await SaveAgentProfileAsync()` />
                    <Button Content="New profile" AutomationProperties.AutomationId="SettingsAgentNew"
                            IsEnabled=`!IsSavingAgentProfile`
                            @Click+=`state.ClearAgentProfile()` />
                    <ProgressRing IsActive=`IsSavingAgentProfile`
                                  Width=`KitchenMetrics.ProgressIndicatorSize`
                                  Height=`KitchenMetrics.ProgressIndicatorSize` />
                </StackPanel>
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
    private WindowDialogService dialogs = null!;
    private ToastsState toasts = null!;

    private bool IsLoading => state.IsLoading;
    private string? ErrorMessage => state.ErrorMessage;
    private bool IsSaving => state.IsSaving;
    private bool IsSavingAgentProfile => state.IsSavingAgentProfile;
    private string? SaveError => state.SaveError;
    private string? SaveSuccess => state.SaveSuccess;
    private string? AgentProfileError => state.AgentProfileError;
    private IReadOnlyList<AgentProfile> AgentProfiles => state.AgentProfiles;
    private string SelectedAgentProfileId => state.SelectedAgentProfileId;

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

    private string AgentProfileNameValue
    {
        get => state.AgentProfileName;
        set => state.AgentProfileName = value;
    }

    private string AgentExecutablePathValue
    {
        get => state.AgentExecutablePath;
        set => state.AgentExecutablePath = value;
    }

    private string AgentArgumentsValue
    {
        get => state.AgentArguments;
        set => state.AgentArguments = value;
    }

    private static Visibility Vis(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;

    [QuickMarkupConstructor]
    private void Ctor(
        SettingsState settingsState,
        WindowDialogService windowDialogs,
        ToastsState toastState)
    {
        state = settingsState;
        dialogs = windowDialogs;
        toasts = toastState;
        Init(settingsState, windowDialogs, toastState);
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

    private async Task SaveAgentProfileAsync()
    {
        if (await state.SaveAgentProfileAsync())
        {
            toasts.Add("Agent profile saved.");
        }
    }

    private async Task RemoveAgentProfileAsync(AgentProfile profile)
    {
        var dialog = new ContentDialog
        {
            Title = "Remove agent profile?",
            Content = $"Remove {profile.DisplayName}? Existing chat metadata will remain, but those sessions can no longer reconnect.",
            PrimaryButtonText = "Remove",
            SecondaryButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Secondary
        };
        AutomationProperties.SetAutomationId(dialog, "SettingsAgentRemoveDialog");

        if (await dialogs.ShowAsync(dialog) != ContentDialogResult.Primary)
        {
            return;
        }

        if (await state.RemoveAgentProfileAsync(profile.Id))
        {
            toasts.Add("Agent profile removed.");
        }
    }
}
