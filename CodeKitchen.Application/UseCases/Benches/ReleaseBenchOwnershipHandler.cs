using CodeKitchen.Application.Abstractions.Events;
using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Application.Mapping;
using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Events;

namespace CodeKitchen.Application.UseCases.Benches;

public sealed class ReleaseBenchOwnershipHandler(
    IUnitOfWorkFactory unitOfWorkFactory,
    IKitchenEventPublisher events,
    IClock clock)
{
    public async Task<Result> ExecuteAsync(long benchNumber, CancellationToken ct)
    {
        await using var uow = await unitOfWorkFactory.BeginAsync(false, ct);
        if (await uow.Kitchen.GetSetupAsync(ct) is null)
        {
            return Result.Fail(KitchenErrorCode.SetupRequired, "Finish kitchen setup first.");
        }

        var bench = await uow.Benches.GetAsync(benchNumber, ct);
        if (bench is null)
        {
            return Result.Fail(KitchenErrorCode.BenchMissing, $"Bench {benchNumber:D2} does not exist.");
        }

        if (bench.AssignedOrderNumber is not null)
        {
            return Result.Fail(
                KitchenErrorCode.BenchBusy,
                $"Bench {bench.Number:D2} is assigned to order #{bench.AssignedOrderNumber.Value:D3}.",
                null,
                "Serve or abandon the order before releasing the bench.");
        }

        await uow.Benches.DeleteAsync(benchNumber, ct);
        await uow.CommitAsync(ct);

        events.Publish(new BenchChanged(benchNumber, BenchChange.Removed, clock.UtcNow));
        return Result.Ok();
    }
}
