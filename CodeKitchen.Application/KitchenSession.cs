using CodeKitchen.Application.Abstractions.Events;
using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.UseCases.Benches;
using CodeKitchen.Application.UseCases.Git;
using CodeKitchen.Application.UseCases.Kitchens;
using CodeKitchen.Application.UseCases.Orders;
using CodeKitchen.Contracts.Api;
using CodeKitchen.Contracts.Benches;
using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Events;
using CodeKitchen.Contracts.Git;
using CodeKitchen.Contracts.Kitchens;
using CodeKitchen.Contracts.Operations;
using CodeKitchen.Contracts.Orders;

namespace CodeKitchen.Application;

public sealed class KitchenSession(
    CreateOrderHandler createOrder,
    StartOrderHandler startOrder,
    FinishOrderHandler finishOrder,
    OrderBoardQuery boardQuery,
    OrderDetailsQuery orderDetailsQuery,
    LogbookQuery logbookQuery,
    BenchListQuery benchListQuery,
    RecheckBenchHandler recheckBench,
    RemoveBenchHandler removeBench,
    ReleaseBenchOwnershipHandler releaseBench,
    RemoveUnusedBenchesHandler removeUnused,
    ListRefsQuery listRefs,
    IKitchenEvents events,
    IKitchenActivationApi activation,
    IWorkspaceApi workspace,
    IOperationApi operations,
    IKitchenSetupApi setupApi)
    : IKitchenSession
{
    public IKitchenSetupApi Setup { get; } = setupApi;

    public IOrderBoardApi Board { get; } = new OrderBoardApi(boardQuery);

    public IOrderApi Orders { get; } = new OrderApi(createOrder, startOrder, finishOrder, orderDetailsQuery);

    public IBenchApi Benches { get; } = new BenchApi(benchListQuery, recheckBench, removeBench, releaseBench, removeUnused);

    public ILogbookApi Logbook { get; } = new LogbookApi(logbookQuery);

    public IGitRefsApi Refs { get; } = new GitRefsApi(listRefs);

    public IWorkspaceApi Workspace { get; } = workspace;

    public IOperationApi Operations { get; } = operations;

    public IKitchenEvents Events { get; } = events;

    public IKitchenActivationApi Activation { get; } = activation;

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private sealed class OrderBoardApi(OrderBoardQuery query) : IOrderBoardApi
    {
        public Task<Result<OrderBoard>> GetAsync(CancellationToken ct) => query.ExecuteAsync(ct);
    }

    private sealed class OrderApi(
        CreateOrderHandler createOrder,
        StartOrderHandler startOrder,
        FinishOrderHandler finishOrder,
        OrderDetailsQuery detailsQuery) : IOrderApi
    {
        public Task<Result<OrderDetail>> GetAsync(long orderNumber, CancellationToken ct) =>
            detailsQuery.ExecuteAsync(orderNumber, ct);

        public Task<Result<OrderDetail>> CreateAsync(CreateOrderRequest request, CancellationToken ct) =>
            createOrder.ExecuteAsync(request, ct);

        public Task<Result<OrderDetail>> StartAsync(StartOrderRequest request) =>
            startOrder.ExecuteAsync(request);

        public Task<Result<OrderDetail>> FinishAsync(FinishOrderRequest request) =>
            finishOrder.ExecuteAsync(request);

        public Task<Result<OrderDetail>> AbandonAndDiscardAsync(long orderNumber) =>
            finishOrder.AbandonAndDiscardAsync(orderNumber);
    }

    private sealed class BenchApi(
        BenchListQuery listQuery,
        RecheckBenchHandler recheckBench,
        RemoveBenchHandler removeBench,
        ReleaseBenchOwnershipHandler releaseBench,
        RemoveUnusedBenchesHandler removeUnused) : IBenchApi
    {
        public Task<Result<BenchList>> GetAsync(CancellationToken ct) => listQuery.ExecuteAsync(ct);

        public Task<Result<BenchInfo>> RecheckAsync(long benchNumber, CancellationToken ct) =>
            recheckBench.ExecuteAsync(benchNumber, ct);

        public Task<Result> RemoveAsync(long benchNumber) => removeBench.ExecuteAsync(benchNumber);

        public Task<Result> ReleaseOwnershipAsync(long benchNumber) =>
            releaseBench.ExecuteAsync(benchNumber, CancellationToken.None);

        public Task<Result<BenchRemovalReport>> RemoveUnusedAsync() => removeUnused.ExecuteAsync();
    }

    private sealed class LogbookApi(LogbookQuery query) : ILogbookApi
    {
        public Task<Result<Logbook>> GetAsync(CancellationToken ct) => query.ExecuteAsync(ct);
    }

    private sealed class GitRefsApi(ListRefsQuery query) : IGitRefsApi
    {
        public Task<Result<RefCatalog>> GetAsync(CancellationToken ct) => query.ExecuteAsync(ct);
    }
}
