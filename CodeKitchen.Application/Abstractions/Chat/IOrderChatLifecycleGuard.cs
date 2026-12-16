using CodeKitchen.Contracts.Common;

namespace CodeKitchen.Application.Abstractions.Chat;

public interface IOrderChatLifecycleGuard
{
    Task<Result<IAsyncDisposable>> AcquireFinishGuardAsync(long orderNumber, CancellationToken ct);
}
