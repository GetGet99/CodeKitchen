using CodeKitchen.Application.Abstractions.Events;
using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Application.Domain.Orders;
using CodeKitchen.Application.Mapping;
using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Events;
using CodeKitchen.Contracts.Orders;

namespace CodeKitchen.Application.UseCases.Orders;

public sealed class CreateOrderHandler(
    IUnitOfWorkFactory unitOfWorkFactory,
    IClock clock,
    IKitchenEventPublisher events)
{
    public async Task<Result<OrderDetail>> ExecuteAsync(CreateOrderRequest request, CancellationToken ct)
    {
        var created = Order.CreatePlanned(request.Title, clock.UtcNow);
        if (!created.IsSuccess)
        {
            return Result<OrderDetail>.Fail(created.Error!);
        }

        await using var uow = await unitOfWorkFactory.BeginAsync(false, ct);
        if (await uow.Kitchen.GetSetupAsync(ct) is null)
        {
            return Result<OrderDetail>.Fail(
                KitchenErrorCode.SetupRequired,
                "Finish kitchen setup before creating orders.");
        }

        var order = created.Value!;
        var number = await uow.Orders.InsertAsync(order, ct);
        order.Number = number;
        await uow.CommitAsync(ct);

        events.Publish(new OrderChanged(number, OrderChange.Created, clock.UtcNow));
        return Result<OrderDetail>.Ok(OrderMapping.ToDetail(order, null));
    }
}
