using CodeKitchen.Application.Abstractions.Events;
using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Application.UseCases.Kitchens;
using CodeKitchen.Contracts.Api;
using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Kitchens;
using Microsoft.Extensions.DependencyInjection;

namespace CodeKitchen.Hosting;

public sealed class CodeKitchenRuntime : IKitchenRuntime
{
    private readonly IAppSettingsApi _settings;
    private readonly IAgentProfilesApi _agentProfiles;
    private readonly OpenKitchenHandler _openKitchen;
    private readonly IServiceProvider _appServices;
    private ServiceProvider? _sessionProvider;
    private KitchenContext? _context;
    private IKitchenSession? _session;
    private bool _disposed;

    public CodeKitchenRuntime(
        IAppSettingsApi settings,
        IAgentProfilesApi agentProfiles,
        OpenKitchenHandler openKitchen,
        IServiceProvider appServices)
    {
        _settings = settings;
        _agentProfiles = agentProfiles;
        _openKitchen = openKitchen;
        _appServices = appServices;
    }

    public IAppSettingsApi Settings => _settings;

    public IAgentProfilesApi AgentProfiles => _agentProfiles;

    public async Task<KitchenOpenResult> OpenKitchenAsync(string folderPath, CancellationToken ct)
    {
        await CloseKitchenAsync();

        var prepared = await _openKitchen.PrepareAsync(folderPath, ct);
        if (prepared.Status == KitchenOpenStatus.ActivatedExistingInstance)
        {
            return new KitchenOpenResult(KitchenOpenStatus.ActivatedExistingInstance, null, null);
        }

        if (prepared.Status == KitchenOpenStatus.Failed || prepared.Context is null)
        {
            return new KitchenOpenResult(KitchenOpenStatus.Failed, null, prepared.Error);
        }

        var context = prepared.Context;
        try
        {
            var (provider, session) = KitchenSessionFactory.Create(context, _settings, _agentProfiles);
            _sessionProvider = provider;
            _context = context;
            _session = session;

            await provider.GetRequiredService<ReconcileKitchenHandler>().ExecuteAsync(ct);
            return new KitchenOpenResult(KitchenOpenStatus.Opened, session, null);
        }
        catch (Exception ex)
        {
            await DisposeSessionAsync();
            await context.Lease.DisposeAsync();
            return new KitchenOpenResult(
                KitchenOpenStatus.Failed,
                null,
                new KitchenError(KitchenErrorCode.Unexpected, "The kitchen could not be opened.", ex.Message, null, null));
        }
    }

    public Task CloseKitchenAsync() => DisposeSessionAsync();

    public async Task<Result<IReadOnlyList<RecentKitchen>>> GetRecentAsync(CancellationToken ct)
    {
        var registry = _appServices.GetRequiredService<IKitchenRegistry>();
        await registry.InitializeAsync(ct);
        var recent = await registry.GetRecentAsync(20, ct);
        return Result<IReadOnlyList<RecentKitchen>>.Ok(recent);
    }

    private async Task DisposeSessionAsync()
    {
        if (_session is not null)
        {
            await _session.DisposeAsync();
            _session = null;
        }

        if (_sessionProvider is not null)
        {
            await _sessionProvider.DisposeAsync();
            _sessionProvider = null;
        }

        if (_context is not null)
        {
            await _context.Lease.DisposeAsync();
            _context = null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        await CloseKitchenAsync();
    }
}
