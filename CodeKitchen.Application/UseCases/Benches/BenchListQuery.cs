using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.Domain.Benches;
using CodeKitchen.Application.Mapping;
using CodeKitchen.Contracts.Benches;
using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Orders;

namespace CodeKitchen.Application.UseCases.Benches;

public sealed class BenchListQuery(IUnitOfWorkFactory unitOfWorkFactory)
{
    public async Task<Result<BenchList>> ExecuteAsync(CancellationToken ct)
    {
        await using var uow = await unitOfWorkFactory.BeginAsync(true, ct);
        var setup = await uow.Kitchen.GetSetupAsync(ct);
        if (setup is null)
        {
            return Result<BenchList>.Fail(KitchenErrorCode.SetupRequired, "Finish kitchen setup first.");
        }

        var benches = await uow.Benches.ListAsync(ct);
        var capacity = new KitchenCapacity(
            benches.Count,
            benches.Count(bench => BenchLifecycle.IsSelectable(bench.State, bench.Health)),
            setup.BenchWarningLimit,
            setup.BenchMaxLimit);

        var infos = benches
            .OrderBy(bench => bench.Number)
            .Select(BenchMapping.ToInfo)
            .ToList();

        return Result<BenchList>.Ok(new BenchList(infos, capacity));
    }
}
