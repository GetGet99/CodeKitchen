using CodeKitchen.Application.Abstractions.Git;
using CodeKitchen.Application.Abstractions.Platform;
using Microsoft.Extensions.DependencyInjection;

namespace CodeKitchen.Git;

public static class DependencyInjection
{
    public static IServiceCollection AddCodeKitchenGit(this IServiceCollection services) =>
        services.AddCodeKitchenGitCore(null);

    public static IServiceCollection AddCodeKitchenGit(this IServiceCollection services, string defaultWorkingDirectory) =>
        services.AddCodeKitchenGitCore(defaultWorkingDirectory);

    private static IServiceCollection AddCodeKitchenGitCore(this IServiceCollection services, string? defaultWorkingDirectory)
    {
        services.AddSingleton(sp => new GitProcess(sp.GetRequiredService<IProcessRunner>())
        {
            DefaultWorkingDirectory = defaultWorkingDirectory
        });
        services.AddSingleton<IGitProbe, GitProbe>();
        services.AddSingleton<IGitBranches, GitBranches>();
        services.AddSingleton<IGitWorktrees, GitWorktrees>();
        return services;
    }
}
