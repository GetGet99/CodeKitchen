using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.UseCases.Kitchens;
using Microsoft.Extensions.DependencyInjection;

namespace CodeKitchen.Storage.Sqlite;

public static class DependencyInjection
{
    public static IServiceCollection AddCodeKitchenStorage(this IServiceCollection services)
    {
        services.AddSingleton<IKitchenRegistry, SqliteKitchenRegistry>();
        services.AddSingleton<IAppSettingsStore, SqliteAppSettingsStore>();
        services.AddSingleton<IAgentProfileStore, SqliteAgentProfileStore>();
        services.AddSingleton<IKitchenDatabase, SqliteKitchenDatabase>();
        services.AddSingleton<SqliteUnitOfWorkFactory>();
        return services;
    }
}
