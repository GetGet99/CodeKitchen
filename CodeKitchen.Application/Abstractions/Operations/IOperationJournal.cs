using CodeKitchen.Application.Domain.Operations;
using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Contracts.Common;

namespace CodeKitchen.Application.Abstractions.Operations;

public interface IOperationJournal
{
    Task<OperationHandle> BeginAsync(IUnitOfWork uow, OperationStart start, CancellationToken ct);

    Task AppendAsync(OperationHandle handle, string line, CancellationToken ct);

    Task SucceedAsync(IUnitOfWork uow, OperationHandle handle, CancellationToken ct);

    Task FailAsync(IUnitOfWork uow, OperationHandle handle, KitchenError error, CancellationToken ct);
}
