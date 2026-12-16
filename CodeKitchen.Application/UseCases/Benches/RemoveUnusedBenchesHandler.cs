using CodeKitchen.Application.Abstractions.Events;
using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Application.Domain.Benches;
using CodeKitchen.Contracts.Benches;
using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Events;

namespace CodeKitchen.Application.UseCases.Benches;

public sealed class RemoveUnusedBenchesHandler(
    IUnitOfWorkFactory unitOfWorkFactory,
    RemoveBenchHandler removeBench,
    IKitchenEventPublisher events,
    IClock clock)
{
    public async Task<Result<BenchRemovalReport>> ExecuteAsync()
    {
        IReadOnlyList<Bench> candidates;
        await using (var read = await unitOfWorkFactory.BeginAsync(true, CancellationToken.None))
        {
            if (await read.Kitchen.GetSetupAsync(CancellationToken.None) is null)
            {
                return Result<BenchRemovalReport>.Fail(KitchenErrorCode.SetupRequired, "Finish kitchen setup first.");
            }

            candidates = (await read.Benches.ListAsync(CancellationToken.None))
                .Where(bench => bench.State == BenchState.Available && bench.Health == BenchHealth.Ok)
                .ToList();
        }

        var results = new List<BenchRemovalResult>();
        foreach (var bench in candidates)
        {
            var result = await removeBench.ExecuteAsync(new BenchRemovalRequest(bench.Number, false));
            results.Add(result.IsSuccess
                ? new BenchRemovalResult(bench.Number, true, null)
                : new BenchRemovalResult(bench.Number, false, result.Error));
        }

        events.Publish(new KitchenReconciled(clock.UtcNow));
        return Result<BenchRemovalReport>.Ok(new BenchRemovalReport(results));
    }
}
