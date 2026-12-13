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

    public KitchenSetupState(IKitchenSetupApi setup, IGitRefsApi refs)
    {
        _setup = setup;
        _refs = refs;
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

            Profile = profileResult.Value;
            if (Profile is not null)
            {
                DefaultBaseRef = Profile.DefaultBaseRef;
                SetupScript = Profile.SetupScript;
                BenchWarningLimit = Profile.BenchWarningLimit.ToString();
                BenchMaxLimit = Profile.BenchMaxLimit.ToString();
                BenchRoot = Profile.BenchRoot ?? "";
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
            else
            {
                ErrorMessage = KitchenErrorFormatter.Format(refsResult.Error!);
            }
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
            var request = new SaveKitchenSetupRequest(
                DefaultBaseRef.Trim(),
                SetupScript,
                warning,
                max,
                string.IsNullOrWhiteSpace(BenchRoot) ? null : BenchRoot.Trim());

            var result = await _setup.SaveSetupAsync(request, CancellationToken.None);
            if (!result.IsSuccess)
            {
                SaveError = KitchenErrorFormatter.Format(result.Error!);
                return false;
            }

            Profile = result.Value;
            SaveSuccess = "Kitchen setup saved.";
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
