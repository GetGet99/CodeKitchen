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
    ReconcileKitchenHandler reconcile,
    ListRefsQuery listRefs,
    IKitchenEvents events,
    IKitchenActivationApi activation,
    IWorkspaceApi workspace,
    IOperationApi operations,
    IKitchenSetupApi setupApi,
    IChatApi chatApi)
    : IKitchenSession
{
    public IKitchenSetupApi Setup { get; } = new SetupApi(setupApi, reconcile);

    public IOrderBoardApi Board { get; } = new OrderBoardApi(boardQuery);

    public IOrderApi Orders { get; } = new OrderApi(createOrder, startOrder, finishOrder, orderDetailsQuery, reconcile);

    public IBenchApi Benches { get; } = new BenchApi(benchListQuery, recheckBench, removeBench, releaseBench, removeUnused, reconcile);

    public ILogbookApi Logbook { get; } = new LogbookApi(logbookQuery);

    public IGitRefsApi Refs { get; } = new GitRefsApi(listRefs);

    public IWorkspaceApi Workspace { get; } = workspace;

    public IOperationApi Operations { get; } = operations;

    public IChatApi Chat { get; } = chatApi;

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
        OrderDetailsQuery detailsQuery,
        ReconcileKitchenHandler reconcile) : IOrderApi
    {
        public Task<Result<OrderDetail>> GetAsync(long orderNumber, CancellationToken ct) =>
            detailsQuery.ExecuteAsync(orderNumber, ct);

        public async Task<Result<OrderDetail>> CreateAsync(CreateOrderRequest request, CancellationToken ct)
        {
            await reconcile.ExecuteAsync(ct);
            return await createOrder.ExecuteAsync(request, ct);
        }

        public async Task<Result<OrderDetail>> StartAsync(StartOrderRequest request)
        {
            await reconcile.ExecuteAsync(CancellationToken.None);
            return await startOrder.ExecuteAsync(request);
        }

        public async Task<Result<OrderDetail>> FinishAsync(FinishOrderRequest request)
        {
            await reconcile.ExecuteAsync(CancellationToken.None);
            return await finishOrder.ExecuteAsync(request);
        }

        public async Task<Result<OrderDetail>> AbandonAndDiscardAsync(long orderNumber)
        {
            await reconcile.ExecuteAsync(CancellationToken.None);
            return await finishOrder.AbandonAndDiscardAsync(orderNumber);
        }
    }

    private sealed class BenchApi(
        BenchListQuery listQuery,
        RecheckBenchHandler recheckBench,
        RemoveBenchHandler removeBench,
        ReleaseBenchOwnershipHandler releaseBench,
        RemoveUnusedBenchesHandler removeUnused,
        ReconcileKitchenHandler reconcile) : IBenchApi
    {
        public Task<Result<BenchList>> GetAsync(CancellationToken ct) => listQuery.ExecuteAsync(ct);

        public Task<Result<BenchInfo>> RecheckAsync(long benchNumber, CancellationToken ct) =>
            recheckBench.ExecuteAsync(benchNumber, ct);

        public async Task<Result> RemoveAsync(BenchRemovalRequest request)
        {
            await reconcile.ExecuteAsync(CancellationToken.None);
            return await removeBench.ExecuteAsync(request);
        }

        public async Task<Result> ReleaseOwnershipAsync(long benchNumber)
        {
            await reconcile.ExecuteAsync(CancellationToken.None);
            return await releaseBench.ExecuteAsync(benchNumber, CancellationToken.None);
        }

        public async Task<Result<BenchRemovalReport>> RemoveUnusedAsync()
        {
            await reconcile.ExecuteAsync(CancellationToken.None);
            return await removeUnused.ExecuteAsync();
        }
    }

    private sealed class SetupApi(
        IKitchenSetupApi setupApi,
        ReconcileKitchenHandler reconcile) : IKitchenSetupApi
    {
        public Task<Result<KitchenProfile?>> GetProfileAsync(CancellationToken ct) =>
            setupApi.GetProfileAsync(ct);

        public async Task<Result<KitchenProfile>> SaveSetupAsync(
            SaveKitchenSetupRequest request,
            CancellationToken ct)
        {
            await reconcile.ExecuteAsync(ct);
            return await setupApi.SaveSetupAsync(request, ct);
        }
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
