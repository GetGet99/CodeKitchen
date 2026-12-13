using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Orders;

namespace CodeKitchen.Contracts.Api;

public interface IOrderBoardApi
{
    Task<Result<OrderBoard>> GetAsync(CancellationToken ct);
}

public interface IOrderApi
{
    Task<Result<OrderDetail>> GetAsync(long orderNumber, CancellationToken ct);

    Task<Result<OrderDetail>> CreateAsync(CreateOrderRequest request, CancellationToken ct);

    Task<Result<OrderDetail>> StartAsync(StartOrderRequest request);

    Task<Result<OrderDetail>> FinishAsync(FinishOrderRequest request);

    Task<Result<OrderDetail>> AbandonAndDiscardAsync(long orderNumber);
}
