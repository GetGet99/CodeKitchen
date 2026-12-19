using CodeKitchen.Contracts.Common;

namespace CodeKitchen.Application.Abstractions.Terminal;

public interface IOrderTerminalLifecycleGuard
{
    Task<Result<IAsyncDisposable>> AcquireFinishGuardAsync(long orderNumber, CancellationToken ct);
}
