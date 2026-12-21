using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Application.Abstractions.Terminal;
using Microsoft.Extensions.DependencyInjection;

namespace CodeKitchen.Platform;

public static class DependencyInjection
{
    public static IServiceCollection AddCodeKitchenPlatform(this IServiceCollection services)
    {
        services.AddSingleton<IProcessRunner, ProcessRunner>();
        services.AddSingleton<IPersistentProcessRunner, PersistentProcessRunner>();
        services.AddSingleton<ITerminalProcessHost, PortaTerminalProcessHost>();
        services.AddSingleton<IPastedImageFileStore, PastedImageFileStore>();
        services.AddSingleton<IProcessStarter, ProcessStarter>();
        services.AddSingleton<IShellRunner, ShellRunner>();
        services.AddSingleton<IFileSystem, FileSystem>();
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<IKitchenPathLayout, KitchenPathLayout>();
        services.AddSingleton<IKitchenInstanceCoordinator, KitchenInstanceCoordinator>();
        services.AddSingleton<IWorkspaceLauncher, WorkspaceLauncher>();
        services.AddSingleton<IOperationLogStore, OperationLogStore>();
        return services;
    }
}
