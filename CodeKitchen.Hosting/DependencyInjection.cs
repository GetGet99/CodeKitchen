using CodeKitchen.Application;
using CodeKitchen.Contracts.Api;
using CodeKitchen.Git;
using CodeKitchen.Platform;
using CodeKitchen.Storage.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace CodeKitchen.Hosting;

public static class DependencyInjection
{
    public static IServiceCollection AddCodeKitchenHosting(this IServiceCollection services)
    {
        services.AddCodeKitchenPlatform();
        services.AddCodeKitchenStorage();
        services.AddCodeKitchenGit();
        services.AddCodeKitchenApplication();

        services.AddSingleton<IAppSettingsApi, AppSettingsApi>();
        services.AddSingleton<IAgentProfilesApi, AgentProfilesApi>();
        services.AddSingleton<IKitchenRuntime, CodeKitchenRuntime>();
        return services;
    }
}
