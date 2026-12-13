using CodeKitchen.Contracts.Kitchens;

namespace CodeKitchen.FE.State;

[QuickRefs("""
    bool IsLoading = true;
    string? ErrorMessage;
    KitchenProfile? Profile;
    string DefaultBaseRef = "";
    string SetupScript = "";
    string BenchWarningLimit = "15";
    string BenchMaxLimit = "20";
    string BenchRoot = "";
    string? SuggestedDefaultRef;
    `IReadOnlyList<string>` LocalBranches = `Array.Empty<string>()`;
    `IReadOnlyList<RemoteRef>` RemoteBranches = `Array.Empty<RemoteRef>()`;
    bool IsSaving;
    string? SaveError;
    string? SaveSuccess;
    """)]
public partial class KitchenSetupState
{
    private readonly IKitchenSetupApi _setup;
    private readonly IGitRefsApi _refs;
    private readonly KitchenShellState _shell;
    private readonly ToastsState _toasts;

    public KitchenSetupState(IKitchenSetupApi setup, IGitRefsApi refs, KitchenShellState shell, ToastsState toasts)
    {
        _setup = setup;
        _refs = refs;
        _shell = shell;
        _toasts = toasts;
    }

    public async Task LoadAsync(CancellationToken ct)
    {
        IsLoading = true;
        ErrorMessage = null;
        var profileResult = await _setup.GetProfileAsync(ct);
        if (!profileResult.IsSuccess)
        {
            ErrorMessage = profileResult.Error!.Message;
            IsLoading = false;
            return;
        }

        Profile = profileResult.Value;
        if (Profile is not null)
        {
            DefaultBaseRef = Profile.DefaultBaseRef;
            SetupScript = Profile.SetupScript;
            BenchWarningLimit = Profile.BenchWarningLimit.ToString();
            BenchMaxLimit = Profile.BenchMaxLimit.ToString();
            BenchRoot = Profile.BenchRoot ?? "";
            IsLoading = false;
            return;
        }

        var refsResult = await _refs.GetAsync(ct);
        if (refsResult.IsSuccess)
        {
            LocalBranches = refsResult.Value!.LocalBranches;
            RemoteBranches = refsResult.Value.RemoteBranches;
            SuggestedDefaultRef = refsResult.Value.SuggestedDefaultRef;
            DefaultBaseRef = SuggestedDefaultRef ?? LocalBranches.FirstOrDefault() ?? "";
        }

        IsLoading = false;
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
            var request = new SaveKitchenSetupRequest(
                DefaultBaseRef.Trim(),
                SetupScript,
                warning,
                max,
                string.IsNullOrWhiteSpace(BenchRoot) ? null : BenchRoot.Trim());

            var result = await _setup.SaveSetupAsync(request, CancellationToken.None);
            if (!result.IsSuccess)
            {
                SaveError = BuildError(result.Error!);
                return false;
            }

            Profile = result.Value;
            SaveSuccess = "Kitchen setup saved.";
            _shell.Navigate(KitchenPage.Board);
            _toasts.Add("Kitchen setup saved.");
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

    private static string BuildError(KitchenError error) =>
        string.IsNullOrWhiteSpace(error.Hint) ? error.Message : $"{error.Message} {error.Hint}";
}
