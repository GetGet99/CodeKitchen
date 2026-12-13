using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Application.Domain.Kitchens;
using CodeKitchen.Application.UseCases.Git;
using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Kitchens;

namespace CodeKitchen.Application.UseCases.Kitchens;

public sealed class SaveKitchenSetupHandler(
    IUnitOfWorkFactory unitOfWorkFactory,
    BaseRefResolver baseRefResolver,
    IFileSystem fileSystem,
    IClock clock,
    KitchenContext context)
{
    public async Task<Result<KitchenProfile>> ExecuteAsync(SaveKitchenSetupRequest request, CancellationToken ct)
    {
        if (request.BenchWarningLimit <= 0 || request.BenchMaxLimit < request.BenchWarningLimit)
        {
            return Result<KitchenProfile>.Fail(
                KitchenErrorCode.InvalidOrderState,
                "The bench limit must be positive and the maximum must be at least the warning limit.");
        }

        if (!string.IsNullOrWhiteSpace(request.BenchRoot) && !Path.IsPathRooted(request.BenchRoot))
        {
            return Result<KitchenProfile>.Fail(
                KitchenErrorCode.InvalidOrderState,
                "The bench root must be an absolute path.");
        }

        var baseRef = await baseRefResolver.ValidateAsync(request.DefaultBaseRef, ct);
        if (!baseRef.IsSuccess)
        {
            return Result<KitchenProfile>.Fail(baseRef.Error!);
        }

        await using var uow = await unitOfWorkFactory.BeginAsync(false, ct);
        var setup = await uow.Kitchen.GetSetupAsync(ct);
        if (setup is null)
        {
            setup = KitchenSetup.New(context.KitchenId, clock.UtcNow);
        }

        var normalizedRequest = request with
        {
            DefaultBaseRef = baseRef.Value!,
            BenchRoot = string.IsNullOrWhiteSpace(request.BenchRoot)
                ? null
                : fileSystem.CanonicalizePath(request.BenchRoot)
        };

        setup.Apply(normalizedRequest, clock.UtcNow);
        await uow.Kitchen.SaveSetupAsync(setup, ct);
        await uow.CommitAsync(ct);

        return Result<KitchenProfile>.Ok(ToProfile(setup));
    }

    private KitchenProfile ToProfile(KitchenSetup setup) =>
        new(
            setup.KitchenId,
            context.KitchenName,
            context.RepositoryRoot,
            setup.DefaultBaseRef,
            setup.SetupScript,
            setup.BenchWarningLimit,
            setup.BenchMaxLimit,
            setup.BenchRoot);
}
