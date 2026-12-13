using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.UseCases.Kitchens;
using CodeKitchen.Contracts.Api;
using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Kitchens;

namespace CodeKitchen.Hosting;

public sealed class AppSettingsApi(IAppSettingsStore store) : IAppSettingsApi
{
    public async Task<Result<AppSettings>> GetAsync(CancellationToken ct)
    {
        var settings = await store.GetAsync(ct);
        return Result<AppSettings>.Ok(settings);
    }

    public async Task<Result> SaveAsync(AppSettings settings, CancellationToken ct)
    {
        await store.SaveAsync(settings, ct);
        return Result.Ok();
    }
}
