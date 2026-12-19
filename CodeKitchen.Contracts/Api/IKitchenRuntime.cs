using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Kitchens;

namespace CodeKitchen.Contracts.Api;

public interface IKitchenRuntime : IAsyncDisposable
{
    IAppSettingsApi Settings { get; }

    IAgentProfilesApi AgentProfiles { get; }

    Task<KitchenOpenResult> OpenKitchenAsync(string folderPath, CancellationToken ct);

    Task CloseKitchenAsync();

    Task<Result<IReadOnlyList<RecentKitchen>>> GetRecentAsync(CancellationToken ct);
}

public interface IAppSettingsApi
{
    Task<Result<AppSettings>> GetAsync(CancellationToken ct);

    Task<Result> SaveAsync(AppSettings settings, CancellationToken ct);
}
