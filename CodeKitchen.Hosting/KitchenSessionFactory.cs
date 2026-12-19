using CodeKitchen.Application;
using CodeKitchen.Application.Abstractions.Events;
using CodeKitchen.Application.Abstractions.Chat;
using CodeKitchen.Application.Abstractions.Git;
using CodeKitchen.Application.Abstractions.Operations;
using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Application.Abstractions.Terminal;
using CodeKitchen.Application.UseCases.Benches;
using CodeKitchen.Application.UseCases.Git;
using CodeKitchen.Application.UseCases.Kitchens;
using CodeKitchen.Application.UseCases.Orders;
using CodeKitchen.Contracts.Api;
using CodeKitchen.Contracts.Benches;
using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Kitchens;
using CodeKitchen.Contracts.Operations;
using CodeKitchen.Agents;
using CodeKitchen.Git;
using CodeKitchen.Platform;
using CodeKitchen.Storage.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace CodeKitchen.Hosting;

public sealed class KitchenSessionFactory
{
    public static (ServiceProvider Provider, IKitchenSession Session) Create(
        KitchenContext context,
        IAppSettingsApi appSettings,
        IAgentProfilesApi agentProfiles)
    {
        var services = new ServiceCollection();
        services.AddSingleton(context);
        services.AddSingleton(appSettings);
        services.AddSingleton(agentProfiles);
        services.AddCodeKitchenApplication();
        services.AddCodeKitchenPlatform();
        services.AddCodeKitchenGit(context.RepositoryRoot);
        services.AddLogging();
        services.AddSingleton<IAgentProvider, AcpAgentProvider>();
        services.AddSingleton<ChatCoordinator>();
        services.AddSingleton<IChatApi>(sp => sp.GetRequiredService<ChatCoordinator>());
        services.AddSingleton<IOrderChatLifecycleGuard>(sp => sp.GetRequiredService<ChatCoordinator>());
        services.AddSingleton<OrderTerminalCoordinator>();
        services.AddSingleton<IOrderTerminalApi>(sp => sp.GetRequiredService<OrderTerminalCoordinator>());
        services.AddSingleton<IOrderTerminalLifecycleGuard>(sp => sp.GetRequiredService<OrderTerminalCoordinator>());

        services.AddSingleton<IUnitOfWorkFactory>(_ => new SqliteUnitOfWorkFactory(context.DatabasePath));
        services.AddSingleton<IKitchenInstanceLease>(context.Lease);
        services.AddSingleton<IKitchenActivationApi, LeaseActivationAdapter>();
        services.AddSingleton<IWorkspaceApi>(sp => new WorkspaceApi(sp.GetRequiredService<IWorkspaceLauncher>(), context));
        services.AddSingleton<IOperationApi>(sp => new OperationApi(
            sp.GetRequiredService<IUnitOfWorkFactory>(),
            sp.GetRequiredService<IOperationLogStore>()));
        services.AddSingleton<IKitchenSetupApi>(sp => new KitchenSetupApi(
            sp.GetRequiredService<SaveKitchenSetupHandler>(),
            sp.GetRequiredService<IUnitOfWorkFactory>(),
            context));

        var provider = services.BuildServiceProvider();
        var session = provider.GetRequiredService<IKitchenSession>();
        return (provider, session);
    }

    private sealed class LeaseActivationAdapter(IKitchenInstanceLease lease) : IKitchenActivationApi
    {
        public IAsyncEnumerable<KitchenActivationRequest> ReadAsync(CancellationToken ct) =>
            lease.ReadActivationRequestsAsync(ct);
    }

    private sealed class WorkspaceApi(IWorkspaceLauncher launcher, KitchenContext context) : IWorkspaceApi
    {
        public Task<Result> OpenBenchAsync(BenchRef bench, WorkspaceTarget target) =>
            launcher.OpenAsync(bench.Path, target, CancellationToken.None);

        public Task<Result> OpenKitchenAsync(WorkspaceTarget target) =>
            launcher.OpenAsync(context.RepositoryRoot, target, CancellationToken.None);
    }

    private sealed class OperationApi(IUnitOfWorkFactory unitOfWorkFactory, IOperationLogStore logStore) : IOperationApi
    {
        private const int TailBytes = 8192;

        public async Task<Result<OperationInfo>> GetAsync(long operationId, CancellationToken ct)
        {
            await using var uow = await unitOfWorkFactory.BeginAsync(true, ct);
            var record = await uow.Operations.GetAsync(operationId, ct);
            if (record is null)
            {
                return Result<OperationInfo>.Fail(KitchenErrorCode.OrderNotFound, $"Operation {operationId} does not exist.");
            }

            var tail = record.LogTail ?? await logStore.ReadTailAsync(record.LogPath, TailBytes, ct);
            return Result<OperationInfo>.Ok(new OperationInfo(
                record.Id,
                record.Kind.ToString(),
                record.State.ToString(),
                tail,
                record.ErrorMessage,
                record.StartedAt,
                record.FinishedAt));
        }
    }

    private sealed class KitchenSetupApi(
        SaveKitchenSetupHandler saveSetup,
        IUnitOfWorkFactory unitOfWorkFactory,
        KitchenContext context) : IKitchenSetupApi
    {
        public async Task<Result<KitchenProfile?>> GetProfileAsync(CancellationToken ct)
        {
            await using var uow = await unitOfWorkFactory.BeginAsync(true, ct);
            var setup = await uow.Kitchen.GetSetupAsync(ct);
            if (setup is null)
            {
                return Result<KitchenProfile?>.Ok(null);
            }

            return Result<KitchenProfile?>.Ok(new KitchenProfile(
                setup.KitchenId,
                context.KitchenName,
                context.RepositoryRoot,
                setup.DefaultBaseRef,
                setup.SetupScript,
                setup.BenchWarningLimit,
                setup.BenchMaxLimit,
                setup.BenchRoot));
        }

        public Task<Result<KitchenProfile>> SaveSetupAsync(SaveKitchenSetupRequest request, CancellationToken ct) =>
            saveSetup.ExecuteAsync(request, ct);
    }
}
