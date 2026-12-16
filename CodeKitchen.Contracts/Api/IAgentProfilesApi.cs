using CodeKitchen.Contracts.Agents;
using CodeKitchen.Contracts.Common;

namespace CodeKitchen.Contracts.Api;

public interface IAgentProfilesApi
{
    Task<Result<IReadOnlyList<AgentProfile>>> ListAsync(CancellationToken ct);

    Task<Result<AgentProfile>> SaveAsync(AgentProfile profile, CancellationToken ct);

    Task<Result> RemoveAsync(string id, CancellationToken ct);
}
