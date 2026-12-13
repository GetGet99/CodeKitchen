using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.Mapping;
using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Orders;

namespace CodeKitchen.Application.UseCases.Orders;

public sealed class OrderDetailsQuery(IUnitOfWorkFactory unitOfWorkFactory)
{
    public async Task<Result<OrderDetail>> ExecuteAsync(long orderNumber, CancellationToken ct)
    {
        await using var uow = await unitOfWorkFactory.BeginAsync(true, ct);
        if (await uow.Kitchen.GetSetupAsync(ct) is null)
        {
            return Result<OrderDetail>.Fail(KitchenErrorCode.SetupRequired, "Finish kitchen setup first.");
        }

        var order = await uow.Orders.GetAsync(orderNumber, ct);
        if (order is null)
        {
            return Result<OrderDetail>.Fail(KitchenErrorCode.OrderNotFound, $"Order #{orderNumber:D3} does not exist.");
        }

        var bench = await uow.Benches.GetByOrderAsync(orderNumber, ct);
        return Result<OrderDetail>.Ok(OrderMapping.ToDetail(order, bench));
    }
}
