using System.Collections.Concurrent;

namespace CodeKitchen.FE.State;

[QuickRefs("""
    bool IsLoading = true;
    string? ErrorMessage;
    bool SetupRequired;
    `IReadOnlyList<OrderCard>` Active = `Array.Empty<OrderCard>()`;
    `IReadOnlyList<OrderCard>` Planned = `Array.Empty<OrderCard>()`;
    `IReadOnlyDictionary<long, OrderChatStatus>` ChatStatuses = `ImmutableDictionary<long, OrderChatStatus>.Empty`;
    KitchenCapacity? Capacity;
    string? ActionError;
    long StartingOrderNumber;
    string StartBaseRef = "";
    `IReadOnlyList<string>` StartLocalBranches = `Array.Empty<string>()`;
    `IReadOnlyList<RemoteRef>` StartRemoteBranches = `Array.Empty<RemoteRef>()`;
    """)]
public partial class OrderBoardState
{
    private readonly IOrderBoardApi _board;
    private readonly IOrderApi _orders;
    private readonly IGitRefsApi _refs;
    private readonly IWorkspaceApi _workspace;
    private readonly IChatApi _chat;
    private readonly OperationFeedState _feed;
    private readonly object _chatStatusGate = new();
    private long _loadGeneration;
    private readonly ConcurrentDictionary<long, long> _chatStatusGenerations = new();

    public OrderBoardState(
        IOrderBoardApi board,
        IOrderApi orders,
        IGitRefsApi refs,
        IWorkspaceApi workspace,
        IChatApi chat,
        OperationFeedState feed)
    {
        _board = board;
        _orders = orders;
        _refs = refs;
        _workspace = workspace;
        _chat = chat;
        _feed = feed;
    }

    public async Task LoadAsync(CancellationToken ct)
    {
        var generation = Interlocked.Increment(ref _loadGeneration);
        IsLoading = true;
        ErrorMessage = null;
        SetupRequired = false;
        try
        {
            var result = await _board.GetAsync(ct);
            if (!result.IsSuccess)
            {
                if (generation != Volatile.Read(ref _loadGeneration))
                {
                    return;
                }

                SetupRequired = result.Error!.Code == KitchenErrorCode.SetupRequired;
                if (!SetupRequired)
                {
                    ErrorMessage = KitchenErrorFormatter.Format(result.Error);
                }

                return;
            }

            if (generation != Volatile.Read(ref _loadGeneration))
            {
                return;
            }

            Active = result.Value!.Active;
            Planned = result.Value.Planned;
            Capacity = result.Value.Capacity;
            var activeNumbers = Active.Select(card => card.Number).ToHashSet();
            lock (_chatStatusGate)
            {
                ChatStatuses = ChatStatuses
                    .Where(pair => activeNumbers.Contains(pair.Key))
                    .ToImmutableDictionary();
            }
            await Task.WhenAll(Active.Select(card => RefreshChatStatusAsync(card.Number, ct)));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            if (generation == Volatile.Read(ref _loadGeneration))
            {
                ErrorMessage = ex.Message;
            }
        }
        finally
        {
            if (generation == Volatile.Read(ref _loadGeneration))
            {
                IsLoading = false;
            }
        }
    }

    public OrderChatStatus GetChatStatus(long orderNumber) =>
        ChatStatuses.TryGetValue(orderNumber, out var status) ? status : OrderChatStatus.None;

    public async Task RefreshChatStatusAsync(long orderNumber, CancellationToken ct)
    {
        if (!Active.Any(card => card.Number == orderNumber))
        {
            return;
        }

        var generation = _chatStatusGenerations.AddOrUpdate(orderNumber, 1, static (_, current) => current + 1);
        try
        {
            var result = await _chat.ListSessionsAsync(orderNumber, ct);
            if (_chatStatusGenerations[orderNumber] != generation
                || !Active.Any(card => card.Number == orderNumber))
            {
                return;
            }

            SetChatStatus(orderNumber, result.IsSuccess
                ? OrderChatStatus.FromSessions(result.Value!)
                : OrderChatStatus.Unknown(KitchenErrorFormatter.Format(result.Error!)));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            if (_chatStatusGenerations.TryGetValue(orderNumber, out var current) && current == generation)
            {
                SetChatStatus(orderNumber, OrderChatStatus.Unknown(ex.Message));
            }
        }
    }

    public async Task<bool> CreateAsync(string title, bool createWithBench)
    {
        ActionError = null;
        var result = await _orders.CreateAsync(
            new CreateOrderRequest(title.Trim()),
            CancellationToken.None);
        if (!result.IsSuccess)
        {
            ActionError = KitchenErrorFormatter.Format(result.Error!);
            return false;
        }

        var created = result.Value!;
        if (createWithBench)
        {
            var started = await StartAsync(new StartOrderRequest(created.Number, null));
            if (!started)
            {
                await LoadAsync(CancellationToken.None);
            }

            return started;
        }

        await LoadAsync(CancellationToken.None);
        return true;
    }

    public async Task<bool> StartAsync(StartOrderRequest request)
    {
        ActionError = null;
        var ok = await _feed.RunAsync($"Starting order #{request.OrderNumber:D3}", () => _orders.StartAsync(request));
        if (!ok)
        {
            ActionError = _feed.ErrorMessage;
            return false;
        }

        await LoadAsync(CancellationToken.None);
        return true;
    }

    public async Task<bool> FinishAsync(long orderNumber, FinishDisposition disposition)
    {
        ActionError = null;
        var label = disposition == FinishDisposition.Served ? "Serving" : "Abandoning";
        var ok = await _feed.RunAsync($"{label} order #{orderNumber:D3}", () => _orders.FinishAsync(new FinishOrderRequest(orderNumber, disposition)));
        if (!ok)
        {
            ActionError = _feed.ErrorMessage;
            return false;
        }

        await LoadAsync(CancellationToken.None);
        return true;
    }

    public async Task<bool> AbandonAndDiscardAsync(long orderNumber)
    {
        ActionError = null;
        var ok = await _feed.RunAsync($"Abandoning order #{orderNumber:D3} with discard", () => _orders.AbandonAndDiscardAsync(orderNumber));
        if (!ok)
        {
            ActionError = _feed.ErrorMessage;
            return false;
        }

        await LoadAsync(CancellationToken.None);
        return true;
    }

    public async Task<bool> OpenStartDialogAsync(long orderNumber)
    {
        ActionError = null;
        StartingOrderNumber = orderNumber;
        StartLocalBranches = Array.Empty<string>();
        StartRemoteBranches = Array.Empty<RemoteRef>();
        StartBaseRef = "";
        try
        {
            var refs = await _refs.GetAsync(CancellationToken.None);
            if (!refs.IsSuccess)
            {
                ActionError = KitchenErrorFormatter.Format(refs.Error!);
                return false;
            }

            var catalog = refs.Value!;
            StartLocalBranches = catalog.LocalBranches;
            StartRemoteBranches = catalog.RemoteBranches;
            var branchOptions = catalog.LocalBranches
                .Concat(catalog.RemoteBranches.Select(remote => remote.FullName))
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            if (branchOptions.Length == 0)
            {
                ActionError = "No branches are available to start this order.";
                return false;
            }

            var preferred = catalog.DefaultBaseRef
                ?? catalog.SuggestedDefaultRef
                ?? catalog.LocalBranches.FirstOrDefault();
            StartBaseRef = preferred is not null && branchOptions.Contains(preferred, StringComparer.Ordinal)
                ? preferred
                : branchOptions[0];
            return true;
        }
        catch (Exception ex)
        {
            ActionError = ex.Message;
            return false;
        }
    }

    public async Task<bool> OpenBenchAsync(BenchRef bench, WorkspaceTarget target)
    {
        ActionError = null;
        var result = await _workspace.OpenBenchAsync(bench, target);
        if (result.IsSuccess)
        {
            return true;
        }

        ActionError = KitchenErrorFormatter.Format(result.Error!);
        return false;
    }

    private void SetChatStatus(long orderNumber, OrderChatStatus status)
    {
        lock (_chatStatusGate)
        {
            ChatStatuses = ChatStatuses.ToImmutableDictionary().SetItem(orderNumber, status);
        }
    }

}
