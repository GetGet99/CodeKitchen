using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.Abstractions.Platform;
using CodeKitchen.Application.Abstractions.Terminal;
using CodeKitchen.Contracts.Benches;
using CodeKitchen.Contracts.Common;
using CodeKitchen.Contracts.Orders;
using CodeKitchen.Contracts.Terminals;

namespace CodeKitchen.Application.UseCases.Orders;

public sealed class StartTerminalHandler(
    IUnitOfWorkFactory unitOfWorkFactory,
    IFileSystem fileSystem,
    ITerminalProcessHost processHost)
{
    public async Task<Result<ITerminalProcessSession>> ExecuteAsync(
        long orderNumber,
        TerminalSize initialSize,
        CancellationToken ct)
    {
        string path;
        await using (var uow = await unitOfWorkFactory.BeginAsync(true, ct))
        {
            if (await uow.Kitchen.GetSetupAsync(ct) is null)
            {
                return Result<ITerminalProcessSession>.Fail(KitchenErrorCode.SetupRequired, "Finish kitchen setup first.");
            }

            var order = await uow.Orders.GetAsync(orderNumber, ct);
            if (order is null)
            {
                return Result<ITerminalProcessSession>.Fail(
                    KitchenErrorCode.OrderNotFound,
                    $"Order #{orderNumber:D3} does not exist.");
            }

            var bench = await uow.Benches.GetByOrderAsync(orderNumber, ct);
            if (order.Status != OrderStatus.Active
                || bench is null
                || bench.AssignedOrderNumber != orderNumber
                || bench.State != BenchState.Occupied)
            {
                return Result<ITerminalProcessSession>.Fail(
                    KitchenErrorCode.InvalidOrderState,
                    $"Order #{orderNumber:D3} must be active with its occupied bench to start a terminal.");
            }

            if (!fileSystem.DirectoryExists(bench.Path))
            {
                return Result<ITerminalProcessSession>.Fail(
                    KitchenErrorCode.BenchMissing,
                    $"Bench {bench.Number:D2} is missing on disk.");
            }

            path = fileSystem.CanonicalizePath(bench.Path);
            if (!fileSystem.DirectoryExists(path))
            {
                return Result<ITerminalProcessSession>.Fail(
                    KitchenErrorCode.BenchMissing,
                    $"Bench {bench.Number:D2} is missing on disk.");
            }
        }

        try
        {
            return Result<ITerminalProcessSession>.Ok(
                await processHost.StartAsync(path, initialSize, ct));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or
                                   System.ComponentModel.Win32Exception or PlatformNotSupportedException)
        {
            return Result<ITerminalProcessSession>.Fail(
                KitchenErrorCode.TerminalStartupFailed,
                "The terminal could not be started.",
                ex.Message,
                "Check that a supported shell is installed, then retry.");
        }
    }
}
