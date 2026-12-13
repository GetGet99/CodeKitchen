namespace CodeKitchen.FE.State;

[QuickRefs("""
    bool IsLoading = true;
    string? ErrorMessage;
    KitchenProfile? Profile;
    string EditorCommand = "";
    string TerminalCommand = "";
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

    public SettingsState(IKitchenSetupApi setup, IAppSettingsApi appSettings)
    {
        _setup = setup;
        _appSettings = appSettings;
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

            Profile = profileResult.Value;
            if (Profile is not null)
            {
                BenchWarningLimit = Profile.BenchWarningLimit.ToString();
                BenchMaxLimit = Profile.BenchMaxLimit.ToString();
                BenchRoot = Profile.BenchRoot ?? "";
            }

            EditorCommand = appResult.Value!.EditorCommand ?? "";
            TerminalCommand = appResult.Value.TerminalCommand ?? "";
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

}
