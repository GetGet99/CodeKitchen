using CodeKitchen.Application.Abstractions.Git;
using CodeKitchen.Contracts.Common;

namespace CodeKitchen.Application.UseCases.Git;

public sealed class BaseRefResolver(IGitProbe probe, IGitBranches branches)
{
    public async Task<Result<string>> ValidateAsync(string reference, CancellationToken ct)
    {
        var candidate = reference.Trim();
        if (candidate.Length == 0)
        {
            return Result<string>.Fail(KitchenErrorCode.BaseRefNotFound, "A base ref is required.");
        }

        var remotes = await probe.ListRemotesAsync(ct);
        var separator = candidate.IndexOf('/');
        if (separator > 0)
        {
            var remote = candidate[..separator];
            var branch = candidate[(separator + 1)..];
            if (remotes.Contains(remote, StringComparer.Ordinal))
            {
                if (await probe.RemoteTrackingRefExistsAsync(candidate, ct))
                {
                    return Result<string>.Ok(candidate);
                }

                var fetch = await branches.FetchAsync(remote, branch);
                if (await probe.RemoteTrackingRefExistsAsync(candidate, ct))
                {
                    return Result<string>.Ok(candidate);
                }

                return Result<string>.Fail(
                    KitchenErrorCode.BaseRefNotFound,
                    $"Remote base ref '{candidate}' does not exist locally and could not be fetched.",
                    string.IsNullOrWhiteSpace(fetch.StandardError) ? null : fetch.StandardError,
                    "Check the remote and branch name, then retry while online.");
            }
        }

        if (await probe.LocalBranchExistsAsync(candidate, ct))
        {
            return Result<string>.Ok(candidate);
        }

        return Result<string>.Fail(
            KitchenErrorCode.BaseRefNotFound,
            $"Base ref '{candidate}' does not exist.",
            null,
            "Select a local branch or a remote-tracking ref such as origin/main.");
    }
}
