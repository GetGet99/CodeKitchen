using CodeKitchen.Application.Abstractions.Git;
using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Application.Domain.Benches;
using CodeKitchen.Application.Domain.Orders;
using CodeKitchen.Application.Mapping;
using CodeKitchen.Contracts.Benches;
using CodeKitchen.Contracts.Common;

namespace CodeKitchen.Application.UseCases.Benches;

public sealed class RecheckBenchHandler(
    IUnitOfWorkFactory unitOfWorkFactory,
    IGitProbe probe,
    BenchHealthProbe healthProbe,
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

        Order? order = null;
        if (bench.AssignedOrderNumber is { } orderNumber)
        {
            order = await uow.Orders.GetAsync(orderNumber, ct);
        }

        var worktrees = fileSystem.DirectoryExists(bench.Path)
            ? await probe.ListWorktreesAsync(ct)
            : [];
        var health = await healthProbe.ProbeAsync(bench, order, worktrees, ct);

        bench.MarkHealth(health.Health, health.Diagnostic);
        await uow.Benches.UpdateAsync(bench, ct);
        await uow.CommitAsync(ct);
        return Result<BenchInfo>.Ok(BenchMapping.ToInfo(bench));
    }
}
