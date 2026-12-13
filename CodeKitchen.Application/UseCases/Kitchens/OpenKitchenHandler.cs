using CodeKitchen.Application.Abstractions.Git;
using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Application.UseCases.Kitchens;
using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Kitchens;

namespace CodeKitchen.Application.UseCases.Kitchens;

public sealed record OpenKitchenPreparation(
    KitchenOpenStatus Status,
    KitchenContext? Context,
    KitchenError? Error);

public sealed class OpenKitchenHandler(
    IGitProbe probe,
    IKitchenRegistry registry,
    IKitchenDatabase database,
    IKitchenPathLayout pathLayout,
    IKitchenInstanceCoordinator instanceCoordinator,
    IFileSystem fileSystem)
{
    public async Task<OpenKitchenPreparation> PrepareAsync(string folderPath, CancellationToken ct)
    {
        if (!fileSystem.DirectoryExists(folderPath))
        {
            return Failed(KitchenErrorCode.NotAGitRepository, $"Folder '{folderPath}' does not exist.");
        }

        await registry.InitializeAsync(ct);
        var identity = await probe.ResolveAsync(folderPath, ct);
        if (!identity.IsSuccess)
        {
            return new OpenKitchenPreparation(KitchenOpenStatus.Failed, null, identity.Error);
        }

        var registered = await registry.UpsertAsync(identity.Value!, ct);
        fileSystem.CreateDirectory(pathLayout.KitchenDirectory(registered.Id));

        var acquisition = await instanceCoordinator.AcquireAsync(registered.Id, ct);
        if (acquisition.Status == KitchenInstanceStatus.ActivatedExisting)
        {
            return new OpenKitchenPreparation(KitchenOpenStatus.ActivatedExistingInstance, null, null);
        }

        if (acquisition.Status == KitchenInstanceStatus.Failed || acquisition.Lease is null)
        {
            return new OpenKitchenPreparation(
                KitchenOpenStatus.Failed,
                null,
                acquisition.Error ?? new KitchenError(KitchenErrorCode.KitchenLocked, "The kitchen is already open.", null, null, null));
        }

        var lease = acquisition.Lease;
        try
        {
            var databasePath = pathLayout.KitchenDatabasePath(registered.Id);
            await database.InitializeAsync(databasePath, ct);

            var context = new KitchenContext(
                registered.Id,
                registered.Name,
                registered.RepositoryRoot,
                registered.GitCommonDir,
                databasePath,
                pathLayout.DefaultBenchRoot(registered.Id),
                pathLayout.LogRoot(registered.Id),
                lease);

            fileSystem.CreateDirectory(context.LogRoot);
            return new OpenKitchenPreparation(KitchenOpenStatus.Opened, context, null);
        }
        catch (Exception ex)
        {
            await lease.DisposeAsync();
            return new OpenKitchenPreparation(
                KitchenOpenStatus.Failed,
                null,
                new KitchenError(KitchenErrorCode.Unexpected, "The kitchen could not be opened.", ex.Message, null, null));
        }
    }

    private static OpenKitchenPreparation Failed(KitchenErrorCode code, string message) =>
        new(KitchenOpenStatus.Failed, null, new KitchenError(code, message, null, null, null));
}
