using CodeKitchen.Application.Domain.Benches;
using CodeKitchen.Application.Domain.Orders;
using CodeKitchen.Contracts.Benches;
using CodeKitchen.Contracts.Orders;

namespace CodeKitchen.Application.Mapping;

public static class BenchMapping
{
    public static BenchInfo ToInfo(Bench bench) =>
        new(
            bench.Number,
            bench.State,
            bench.Health,
            bench.Path,
            bench.AssignedOrderNumber,
            bench.CreatedAt,
            bench.LastPreparedAt,
            bench.Diagnostic);

    public static BenchRef ToRef(Bench bench) =>
        new(bench.Number, bench.Path, bench.State, bench.Health);
}

public static class OrderMapping
{
    public static OrderCard ToCard(Order order, Bench? bench) =>
        new(
            order.Number,
            order.Title,
            order.Status,
            order.BranchName,
            order.BaseRef,
            bench is null ? null : BenchMapping.ToRef(bench),
            order.CreatedAt,
            order.StartedAt,
            order.FinishedAt,
            order.Diagnostic);

    public static OrderDetail ToDetail(Order order, Bench? bench) =>
        new(
            order.Number,
            order.Title,
            order.Status,
            order.BranchName,
            order.BaseRef,
            bench is null ? null : BenchMapping.ToInfo(bench),
            order.CreatedAt,
            order.StartedAt,
            order.FinishedAt,
            order.Diagnostic);
}
