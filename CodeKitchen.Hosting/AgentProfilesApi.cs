using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Contracts.Agents;
using CodeKitchen.Contracts.Api;
using CodeKitchen.Contracts.Common;

namespace CodeKitchen.Hosting;

public sealed class AgentProfilesApi(IAgentProfileStore store) : IAgentProfilesApi
{
    public async Task<Result<IReadOnlyList<AgentProfile>>> ListAsync(CancellationToken ct) =>
        Result<IReadOnlyList<AgentProfile>>.Ok(await store.ListAsync(ct));

    public async Task<Result<AgentProfile>> SaveAsync(AgentProfile profile, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(profile.Id)
            || string.IsNullOrWhiteSpace(profile.DisplayName)
            || string.IsNullOrWhiteSpace(profile.ExecutablePath)
            || profile.Id.Contains('\0')
            || profile.DisplayName.Contains('\0')
            || profile.ExecutablePath.Contains('\0')
            || profile.Arguments.Any(argument => argument.Contains('\0')))
        {
            return Result<AgentProfile>.Fail(
                KitchenErrorCode.AgentProfileInvalid,
                "Enter an agent name and executable path, and remove unsupported control characters.");
        }

        var normalized = profile with
        {
            Id = profile.Id.Trim(),
            DisplayName = profile.DisplayName.Trim(),
            ExecutablePath = profile.ExecutablePath.Trim(),
            Arguments = profile.Arguments.ToArray()
        };
        await store.SaveAsync(normalized, ct);
        return Result<AgentProfile>.Ok(normalized);
    }

    public async Task<Result> RemoveAsync(string id, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return Result.Fail(KitchenErrorCode.AgentProfileInvalid, "An agent profile id is required.");
        }

        return await store.RemoveAsync(id, ct)
            ? Result.Ok()
            : Result.Fail(KitchenErrorCode.AgentProfileNotFound, "The agent profile no longer exists.");
    }
}
