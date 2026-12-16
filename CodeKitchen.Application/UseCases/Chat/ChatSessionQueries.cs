using CodeKitchen.Application.Abstractions.Persistence;
using CodeKitchen.Application.Mapping;
using CodeKitchen.Contracts.Agents;
using CodeKitchen.Contracts.Common;

namespace CodeKitchen.Application.UseCases.Chat;

public sealed class ChatSessionQueries(IUnitOfWorkFactory unitOfWorkFactory)
{
    public async Task<Result<IReadOnlyList<ChatSessionSummary>>> ListAsync(
        long orderNumber,
        CancellationToken ct)
    {
        await using var uow = await unitOfWorkFactory.BeginAsync(true, ct);
        if (await uow.Orders.GetAsync(orderNumber, ct) is null)
        {
            return Result<IReadOnlyList<ChatSessionSummary>>.Fail(
                KitchenErrorCode.OrderNotFound,
                $"Order #{orderNumber:D3} does not exist.");
        }

        var sessions = await uow.ChatSessions.ListByOrderAsync(orderNumber, ct);
        return Result<IReadOnlyList<ChatSessionSummary>>.Ok(
            sessions.Select(ChatSessionMapping.ToSummary).ToArray());
    }

    public async Task<Result<ChatSessionSummary>> GetAsync(string sessionId, CancellationToken ct)
    {
        await using var uow = await unitOfWorkFactory.BeginAsync(true, ct);
        var session = await uow.ChatSessions.GetAsync(sessionId, ct);
        return session is null
            ? Result<ChatSessionSummary>.Fail(
                KitchenErrorCode.ChatSessionNotFound,
                "The chat session does not exist.")
            : Result<ChatSessionSummary>.Ok(ChatSessionMapping.ToSummary(session));
    }
}
