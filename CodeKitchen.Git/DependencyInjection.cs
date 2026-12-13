using CodeKitchen.Application.Abstractions.Git;
using Microsoft.Extensions.DependencyInjection;

namespace CodeKitchen.Git;

public static class DependencyInjection
{
    public static IServiceCollection AddCodeKitchenGit(this IServiceCollection services)
    {
        services.AddSingleton<GitProcess>();
        services.AddSingleton<IGitProbe, GitProbe>();
        services.AddSingleton<IGitBranches, GitBranches>();
        services.AddSingleton<IGitWorktrees, GitWorktrees>();
        return services;
    }
}
