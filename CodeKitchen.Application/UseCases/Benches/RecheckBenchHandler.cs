using CodeKitchen.Application.Abstractions.Git;
using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Application.Domain.Benches;
using CodeKitchen.Application.Mapping;
using CodeKitchen.Contracts.Benches;
using CodeKitchen.Contracts.Common;

namespace CodeKitchen.Application.UseCases.Benches;

public sealed class RecheckBenchHandler(
    IUnitOfWorkFactory unitOfWorkFactory,
    IGitProbe probe,
    IFileSystem fileSystem)
{
    public async Task<Result<BenchInfo>> ExecuteAsync(long benchNumber, CancellationToken ct)
    {
        await using var uow = await unitOfWorkFactory.BeginAsync(false, ct);
        var bench = await uow.Benches.GetAsync(benchNumber, ct);
        if (bench is null)
        {
            return Result<BenchInfo>.Fail(KitchenErrorCode.BenchMissing, $"Bench {benchNumber:D2} does not exist.");
        }

        if (!fileSystem.DirectoryExists(bench.Path))
        {
            bench.MarkHealth(BenchHealth.Missing, "The bench directory is missing on disk.");
            await uow.Benches.UpdateAsync(bench, ct);
            await uow.CommitAsync(ct);
            return Result<BenchInfo>.Ok(BenchMapping.ToInfo(bench));
        }

        var worktrees = await probe.ListWorktreesAsync(ct);
        var canonicalPath = fileSystem.CanonicalizePath(bench.Path);
        var worktree = worktrees.FirstOrDefault(candidate =>
            string.Equals(fileSystem.CanonicalizePath(candidate.Path), canonicalPath, StringComparison.Ordinal));

        if (worktree is null)
        {
            bench.MarkHealth(BenchHealth.Broken, "The bench path is not a registered git worktree.");
            await uow.Benches.UpdateAsync(bench, ct);
            await uow.CommitAsync(ct);
            return Result<BenchInfo>.Ok(BenchMapping.ToInfo(bench));
        }

        if (bench.AssignedOrderNumber is not null && bench.State != BenchState.Available)
        {
            bench.MarkHealth(BenchHealth.Ok, null);
            await uow.Benches.UpdateAsync(bench, ct);
            await uow.CommitAsync(ct);
            return Result<BenchInfo>.Ok(BenchMapping.ToInfo(bench));
        }

        var status = await probe.GetWorktreeStatusAsync(bench.Path, ct);
        if (status.OperationInProgress is not null)
        {
            bench.MarkHealth(BenchHealth.Broken, $"Git operation in progress: {status.OperationInProgress}.");
        }
        else if (!status.IsClean)
        {
            bench.MarkHealth(BenchHealth.Dirty, "The bench has uncommitted changes.");
        }
        else
        {
            bench.MarkHealth(BenchHealth.Ok, null);
        }

        await uow.Benches.UpdateAsync(bench, ct);
        await uow.CommitAsync(ct);
        return Result<BenchInfo>.Ok(BenchMapping.ToInfo(bench));
    }
}
