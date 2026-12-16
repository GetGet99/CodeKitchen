namespace CodeKitchen.FE.State;

[QuickRefs("""
    `IReadOnlyList<AgentProfile>` AgentProfiles = `Array.Empty<AgentProfile>()`;
    string SelectedAgentProfileId = "";
    string AgentProfileName = "";
    string AgentExecutablePath = "";
    string AgentArguments = "";
    string? AgentProfileError;
    bool IsSavingAgentProfile;
    """)]
[QuickRefs("""
    bool IsLoading = true;
    string? ErrorMessage;
    KitchenProfile? Profile;
    string? EditorCommand;
    string? TerminalCommand;
    string BenchWarningLimit = "15";
    string BenchMaxLimit = "20";
    string BenchRoot = "";
    bool IsSaving;
    string? SaveError;
    string? SaveSuccess;
    """)]
public partial class SettingsState
{
    private readonly IKitchenSetupApi _setup;
    private readonly IAppSettingsApi _appSettings;
    private readonly IAgentProfilesApi _agentProfiles;

    public SettingsState(
        IKitchenSetupApi setup,
        IAppSettingsApi appSettings,
        IAgentProfilesApi agentProfiles)
    {
        _setup = setup;
        _appSettings = appSettings;
        _agentProfiles = agentProfiles;
    }

    public async Task LoadAsync(CancellationToken ct)
    {
        IsLoading = true;
        ErrorMessage = null;
        try
        {
            var profileResult = await _setup.GetProfileAsync(ct);
            if (!profileResult.IsSuccess)
            {
                ErrorMessage = KitchenErrorFormatter.Format(profileResult.Error!);
                return;
            }

            var appResult = await _appSettings.GetAsync(ct);
            if (!appResult.IsSuccess)
            {
                ErrorMessage = KitchenErrorFormatter.Format(appResult.Error!);
                return;
            }

            var agentProfilesResult = await _agentProfiles.ListAsync(ct);
            if (!agentProfilesResult.IsSuccess)
            {
                ErrorMessage = KitchenErrorFormatter.Format(agentProfilesResult.Error!);
                return;
            }

            Profile = profileResult.Value;
            if (Profile is not null)
            {
                BenchWarningLimit = Profile.BenchWarningLimit.ToString();
                BenchMaxLimit = Profile.BenchMaxLimit.ToString();
                BenchRoot = Profile.BenchRoot ?? "";
            }

            EditorCommand = appResult.Value!.EditorCommand;
            TerminalCommand = appResult.Value.TerminalCommand;
            AgentProfiles = agentProfilesResult.Value!;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsLoading = false;
        }
    }

    public async Task<bool> SaveAsync()
    {
        if (!int.TryParse(BenchWarningLimit, out var warning) || !int.TryParse(BenchMaxLimit, out var max))
        {
            SaveError = "Bench limits must be whole numbers.";
            return false;
        }

        if (warning <= 0 || max < warning)
        {
            SaveError = "The bench warning limit must be positive and no greater than the maximum.";
            return false;
        }

        IsSaving = true;
        SaveError = null;
        SaveSuccess = null;
        try
        {
            if (Profile is not null)
            {
                var request = new SaveKitchenSetupRequest(
                    Profile.DefaultBaseRef,
                    Profile.SetupScript,
                    warning,
                    max,
                    string.IsNullOrWhiteSpace(BenchRoot) ? null : BenchRoot.Trim());

                var setupResult = await _setup.SaveSetupAsync(request, CancellationToken.None);
                if (!setupResult.IsSuccess)
                {
                    SaveError = KitchenErrorFormatter.Format(setupResult.Error!);
                    return false;
                }

                Profile = setupResult.Value;
            }

            var appSettingsResult = await _appSettings.SaveAsync(
                new AppSettings(string.IsNullOrWhiteSpace(EditorCommand) ? null : EditorCommand.Trim(),
                                string.IsNullOrWhiteSpace(TerminalCommand) ? null : TerminalCommand.Trim()),
                CancellationToken.None);
            if (!appSettingsResult.IsSuccess)
            {
                SaveError = KitchenErrorFormatter.Format(appSettingsResult.Error!);
                return false;
            }

            SaveSuccess = "Settings saved.";
            return true;
        }
        catch (Exception ex)
        {
            SaveError = ex.Message;
            return false;
        }
        finally
        {
            IsSaving = false;
        }
    }

    public void EditAgentProfile(AgentProfile profile)
    {
        SelectedAgentProfileId = profile.Id;
        AgentProfileName = profile.DisplayName;
        AgentExecutablePath = profile.ExecutablePath;
        AgentArguments = string.Join('\n', profile.Arguments);
        AgentProfileError = null;
    }

    public void ClearAgentProfile()
    {
        SelectedAgentProfileId = string.Empty;
        AgentProfileName = string.Empty;
        AgentExecutablePath = string.Empty;
        AgentArguments = string.Empty;
        AgentProfileError = null;
    }

    public async Task<bool> SaveAgentProfileAsync()
    {
        IsSavingAgentProfile = true;
        AgentProfileError = null;
        try
        {
            var arguments = string.IsNullOrEmpty(AgentArguments)
                ? Array.Empty<string>()
                : AgentArguments.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
            var profile = new AgentProfile(
                string.IsNullOrEmpty(SelectedAgentProfileId)
                    ? Guid.NewGuid().ToString("N")
                    : SelectedAgentProfileId,
                AgentProfileName,
                AgentExecutablePath,
                arguments);
            var saved = await _agentProfiles.SaveAsync(profile, CancellationToken.None);
            if (!saved.IsSuccess)
            {
                AgentProfileError = KitchenErrorFormatter.Format(saved.Error!);
                return false;
            }

            SelectedAgentProfileId = saved.Value!.Id;
            var profiles = await _agentProfiles.ListAsync(CancellationToken.None);
            if (!profiles.IsSuccess)
            {
                AgentProfileError = KitchenErrorFormatter.Format(profiles.Error!);
                return false;
            }

            AgentProfiles = profiles.Value!;
            return true;
        }
        catch (Exception ex)
        {
            AgentProfileError = ex.Message;
            return false;
        }
        finally
        {
            IsSavingAgentProfile = false;
        }
    }

    public async Task<bool> RemoveAgentProfileAsync(string id)
    {
        AgentProfileError = null;
        try
        {
            var removed = await _agentProfiles.RemoveAsync(id, CancellationToken.None);
            if (!removed.IsSuccess)
            {
                AgentProfileError = KitchenErrorFormatter.Format(removed.Error!);
                return false;
            }

            var profiles = await _agentProfiles.ListAsync(CancellationToken.None);
            if (!profiles.IsSuccess)
            {
                AgentProfileError = KitchenErrorFormatter.Format(profiles.Error!);
                return false;
            }

            AgentProfiles = profiles.Value!;
            if (SelectedAgentProfileId == id)
            {
                ClearAgentProfile();
            }

            return true;
        }
        catch (Exception ex)
        {
            AgentProfileError = ex.Message;
            return false;
        }
    }

}
