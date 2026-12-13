using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.Domain.Benches;
using CodeKitchen.Application.Domain.Orders;
using CodeKitchen.Application.Mapping;
using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Orders;

namespace CodeKitchen.Application.UseCases.Orders;

public sealed class OrderBoardQuery(IUnitOfWorkFactory unitOfWorkFactory)
{
    public async Task<Result<OrderBoard>> ExecuteAsync(CancellationToken ct)
    {
        await using var uow = await unitOfWorkFactory.BeginAsync(true, ct);
        var setup = await uow.Kitchen.GetSetupAsync(ct);
        if (setup is null)
        {
            return Result<OrderBoard>.Fail(KitchenErrorCode.SetupRequired, "Finish kitchen setup first.");
        }

        var orders = await uow.Orders.ListAsync(ct);
        var benches = await uow.Benches.ListAsync(ct);
        var benchByOrder = benches
            .Where(bench => bench.AssignedOrderNumber is not null)
            .ToDictionary(bench => bench.AssignedOrderNumber!.Value);

        OrderCard ToCard(Order order) =>
            OrderMapping.ToCard(order, benchByOrder.GetValueOrDefault(order.Number));

        var active = orders
            .Where(order => order.Status is OrderStatus.Active or OrderStatus.Paused)
            .OrderByDescending(order => order.UpdatedAt)
            .Select(ToCard)
            .ToList();

        var planned = orders
            .Where(order => order.Status == OrderStatus.Planned)
            .OrderByDescending(order => order.CreatedAt)
            .Select(ToCard)
            .ToList();

        var capacity = new KitchenCapacity(
            benches.Count,
            benches.Count(bench => BenchLifecycle.IsSelectable(bench.State, bench.Health)),
            setup.BenchWarningLimit,
            setup.BenchMaxLimit);

        return Result<OrderBoard>.Ok(new OrderBoard(active, planned, capacity));
    }
}
