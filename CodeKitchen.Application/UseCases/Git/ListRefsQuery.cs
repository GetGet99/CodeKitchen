using CodeKitchen.Application.Abstractions.Git;
using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Git;

namespace CodeKitchen.Application.UseCases.Git;

public sealed class ListRefsQuery(IUnitOfWorkFactory unitOfWorkFactory, IGitProbe probe)
{
    public async Task<Result<RefCatalog>> ExecuteAsync(CancellationToken ct)
    {
        await using var uow = await unitOfWorkFactory.BeginAsync(true, ct);
        var setup = await uow.Kitchen.GetSetupAsync(ct);
        var local = await probe.ListLocalBranchesAsync(ct);
        var remote = await probe.ListRemoteTrackingBranchesAsync(ct);
        var suggested = await probe.GetSuggestedDefaultRefAsync(ct);

        return Result<RefCatalog>.Ok(new RefCatalog(
            local,
            remote,
            setup?.DefaultBaseRef,
            suggested));
    }
}
