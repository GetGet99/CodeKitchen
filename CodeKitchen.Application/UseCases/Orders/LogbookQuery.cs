using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.Mapping;
using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Orders;

namespace CodeKitchen.Application.UseCases.Orders;

public sealed class LogbookQuery(IUnitOfWorkFactory unitOfWorkFactory)
{
    public async Task<Result<Logbook>> ExecuteAsync(CancellationToken ct)
    {
        await using var uow = await unitOfWorkFactory.BeginAsync(true, ct);
        if (await uow.Kitchen.GetSetupAsync(ct) is null)
        {
            return Result<Logbook>.Fail(KitchenErrorCode.SetupRequired, "Finish kitchen setup first.");
        }

        var orders = await uow.Orders.ListAsync(ct);
        var finished = orders
            .Where(order => order.Status is OrderStatus.Served or OrderStatus.Abandoned)
            .OrderByDescending(order => order.FinishedAt ?? order.UpdatedAt)
            .Select(order => OrderMapping.ToCard(order, null))
            .ToList();

        return Result<Logbook>.Ok(new Logbook(finished));
    }
}
