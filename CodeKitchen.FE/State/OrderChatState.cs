using System.Collections.ObjectModel;
using System.Collections.Concurrent;

namespace CodeKitchen.FE.State;

public sealed record ChatTimelineItem(
    string Id,
    string Speaker,
    string Text,
    ChatToolActivity? Tool,
    bool IsPending);

public sealed record ChatQuestionView(
    ChatQuestionRequest Request,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Answers);

[QuickRefs("""
    long? OrderNumber;
    bool CanCreateSessions;
    bool IsLoading;
    bool IsOpeningSession;
    bool IsPreparingSession;
    bool IsSending;
    bool IsUpdatingConfiguration;
    string PromptDraft = "";
    string? ErrorMessage;
    string? ActionError;
    AgentProfile? SelectedProfile;
    ChatSessionSummary? SelectedSession;
    ChatTranscript? SelectedTranscript;
    """)]
public partial class OrderChatState : IAsyncDisposable
{
    private readonly IChatApi _chat;
    private readonly IAgentProfilesApi _profilesApi;
    private readonly ConcurrentDictionary<string, ChatTranscript> _transcripts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, SessionSubscription> _subscriptions = new(StringComparer.Ordinal);
    private long _loadGeneration;
    private bool _disposed;

    public OrderChatState(IChatApi chat, IAgentProfilesApi profilesApi)
    {
        _chat = chat;
        _profilesApi = profilesApi;
    }

    public ObservableCollection<AgentProfile> Profiles { get; } = [];

    public ObservableCollection<ChatSessionSummary> Sessions { get; } = [];

    public ObservableCollection<ChatConfigurationOption> ConfigurationOptions { get; } = [];

    public ChatSessionPreparation? Preparation { get; private set; }

    public bool CanSendPrompt => CanCreateSessions
        && SelectedSession is { Status: ChatSessionStatus.Idle or ChatSessionStatus.Failed };

    public bool CanCancelTurn => SelectedSession is
        { Capabilities.TurnCancellation: true, Status: ChatSessionStatus.Working or ChatSessionStatus.NeedsPermission };

    public async Task LoadOrderAsync(long orderNumber, bool canCreateSessions, CancellationToken ct)
    {
        var generation = Interlocked.Increment(ref _loadGeneration);
        var orderChanged = OrderNumber != orderNumber;
        if (orderChanged || !canCreateSessions)
        {
            await StopSubscriptionsAsync();
        }

        if (orderChanged)
        {
            _transcripts.Clear();
            Sessions.Clear();
            Profiles.Clear();
            SelectedSession = null;
            SelectedTranscript = null;
            SelectedProfile = null;
            PromptDraft = "";
            ConfigurationOptions.Clear();
        }

        OrderNumber = orderNumber;
        CanCreateSessions = canCreateSessions;
        IsLoading = true;
        ErrorMessage = null;
        ActionError = null;
        try
        {
            var sessionsTask = _chat.ListSessionsAsync(orderNumber, ct);
            var profilesTask = canCreateSessions
                ? _profilesApi.ListAsync(ct)
                : Task.FromResult(Result<IReadOnlyList<AgentProfile>>.Ok(Array.Empty<AgentProfile>()));
            await Task.WhenAll(sessionsTask, profilesTask);
            if (generation != Volatile.Read(ref _loadGeneration))
            {
                return;
            }

            var sessionsResult = await sessionsTask;
            if (!sessionsResult.IsSuccess)
            {
                ErrorMessage = KitchenErrorFormatter.Format(sessionsResult.Error!);
                return;
            }

            ReplaceSessions(sessionsResult.Value!);
            var profilesResult = await profilesTask;
            if (!profilesResult.IsSuccess)
            {
                ErrorMessage = KitchenErrorFormatter.Format(profilesResult.Error!);
                return;
            }

            Profiles.Clear();
            foreach (var profile in profilesResult.Value!)
            {
                Profiles.Add(profile);
            }

            if (SelectedProfile is null || !Profiles.Any(profile => profile.Id == SelectedProfile.Id))
            {
                SelectedProfile = Profiles.Count == 1 ? Profiles[0] : null;
            }

            if (SelectedSession is { } selected)
            {
                SelectedTranscript = GetTranscript(selected.Id);
            }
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

    public async Task RefreshSessionsAsync(long orderNumber, CancellationToken ct)
    {
        if (OrderNumber != orderNumber)
        {
            return;
        }

        var generation = _loadGeneration;
        try
        {
            var result = await _chat.ListSessionsAsync(orderNumber, ct);
            if (generation != _loadGeneration || !result.IsSuccess)
            {
                return;
            }

            ReplaceSessions(result.Value!);
            if (SelectedSession is { } selected)
            {
                SelectedTranscript = GetTranscript(selected.Id);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
    }

    public async Task<Result<ChatSessionPreparation>> PrepareNewSessionAsync(CancellationToken ct)
    {
        ActionError = null;
        if (!CanCreateSessions || OrderNumber is not { } orderNumber)
        {
            return Result<ChatSessionPreparation>.Fail(
                KitchenErrorCode.InvalidOrderState,
                "Chat sessions can only be created for an active order.");
        }

        if (SelectedProfile is not { } profile)
        {
            ActionError = Profiles.Count == 0
                ? "Configure an agent profile in Settings before starting a chat."
                : "Choose an agent profile before starting a chat.";
            return Result<ChatSessionPreparation>.Fail(
                KitchenErrorCode.AgentProfileNotFound,
                ActionError);
        }

        IsPreparingSession = true;
        try
        {
            var result = await _chat.PrepareSessionAsync(
                new CreateChatSessionRequest(orderNumber, profile.Id),
                ct);
            if (result.IsSuccess)
            {
                Preparation = result.Value;
            }
            else
            {
                ActionError = KitchenErrorFormatter.Format(result.Error!);
            }

            return result;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            ActionError = ex.Message;
            return Result<ChatSessionPreparation>.Fail(KitchenErrorCode.AgentStartupFailed, ex.Message);
        }
        finally
        {
            IsPreparingSession = false;
        }
    }

    public async Task<bool> CreatePreparedSessionAsync(bool acceptRestoreWarning, CancellationToken ct)
    {
        if (Preparation is not { } preparation)
        {
            ActionError = "Prepare a new chat session before creating it.";
            return false;
        }

        IsPreparingSession = true;
        ActionError = null;
        try
        {
            var result = await _chat.CreateSessionAsync(
                preparation.PreparationId,
                acceptRestoreWarning,
                ct);
            Preparation = null;
            if (!result.IsSuccess)
            {
                ActionError = KitchenErrorFormatter.Format(result.Error!);
                return false;
            }

            AddOrReplaceSession(result.Value!);
            await SelectSessionAsync(result.Value!.Id, ct);
            return true;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            Preparation = null;
            ActionError = ex.Message;
            return false;
        }
        finally
        {
            IsPreparingSession = false;
        }
    }

    public async Task CancelPreparationAsync(CancellationToken ct)
    {
        if (Preparation is not { } preparation)
        {
            return;
        }

        Preparation = null;
        var result = await _chat.CancelPreparationAsync(preparation.PreparationId, ct);
        if (!result.IsSuccess)
        {
            ActionError = KitchenErrorFormatter.Format(result.Error!);
        }
    }

    public async Task SelectSessionAsync(string sessionId, CancellationToken ct)
    {
        var session = Sessions.FirstOrDefault(item => item.Id == sessionId);
        if (session is null)
        {
            SelectedSession = null;
            SelectedTranscript = null;
            ConfigurationOptions.Clear();
            ErrorMessage = null;
            ActionError = null;
            return;
        }

        if (SelectedSession is { } previous && previous.Id != sessionId)
        {
            await StopSubscriptionAsync(previous.Id);
            ConfigurationOptions.Clear();
        }
        else if (session.Status is ChatSessionStatus.Unavailable or ChatSessionStatus.Interrupted)
        {
            await StopSubscriptionAsync(sessionId);
            ConfigurationOptions.Clear();
        }

        SelectedSession = session;
        SelectedTranscript = GetTranscript(session.Id);
        ErrorMessage = null;
        ActionError = null;
        if (!CanCreateSessions || _subscriptions.ContainsKey(sessionId))
        {
            return;
        }

        IsOpeningSession = true;
        try
        {
            var opened = await _chat.OpenSessionAsync(sessionId, ct);
            if (!opened.IsSuccess)
            {
                ErrorMessage = KitchenErrorFormatter.Format(opened.Error!);
                await RefreshSessionsAsync(session.OrderNumber, ct);
                return;
            }

            ReplaceConfigurationOptions(
                session.Capabilities.AgentConfigurationOptions
                    ? opened.Value!
                    : []);

            var refreshed = await _chat.GetSessionAsync(sessionId, ct);
            if (refreshed.IsSuccess)
            {
                AddOrReplaceSession(refreshed.Value!);
                SelectedSession = refreshed.Value;
            }

            var subscription = new SessionSubscription(sessionId);
            _subscriptions.Add(sessionId, subscription);
            subscription.Pump = PumpSessionEventsAsync(subscription);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsOpeningSession = false;
        }
    }

    public async Task<bool> SendPromptAsync(CancellationToken ct)
    {
        if (SelectedSession is not { } session || !CanSendPrompt)
        {
            return false;
        }

        var text = PromptDraft.Trim();
        if (text.Length == 0)
        {
            ActionError = "Enter a message before sending.";
            return false;
        }

        IsSending = true;
        ActionError = null;
        var transcript = SelectedTranscript;
        var optimisticMessageId = transcript?.AddUserMessage(text);
        try
        {
            var result = await _chat.SendPromptAsync(new ChatPromptRequest(session.Id, text), ct);
            if (!result.IsSuccess)
            {
                RemoveOptimisticMessage(transcript, optimisticMessageId);
                ActionError = KitchenErrorFormatter.Format(result.Error!);
                return false;
            }

            if (SelectedSession?.Id == session.Id)
            {
                PromptDraft = "";
            }

            await RefreshSessionsAsync(session.OrderNumber, ct);
            return true;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            RemoveOptimisticMessage(transcript, optimisticMessageId);
            ActionError = ex.Message;
            return false;
        }
        finally
        {
            IsSending = false;
        }
    }

    public async Task CancelTurnAsync(CancellationToken ct)
    {
        if (SelectedSession is not { } session || !CanCancelTurn)
        {
            return;
        }

        ActionError = null;
        var result = await _chat.CancelTurnAsync(session.Id, ct);
        if (!result.IsSuccess)
        {
            ActionError = KitchenErrorFormatter.Format(result.Error!);
        }
    }

    public async Task SetConfigurationOptionAsync(
        string optionId,
        string value,
        CancellationToken ct)
    {
        if (SelectedSession is not { } session
            || !session.Capabilities.AgentConfigurationOptions
            || IsUpdatingConfiguration)
        {
            return;
        }

        IsUpdatingConfiguration = true;
        ActionError = null;
        try
        {
            var result = await _chat.SetConfigurationOptionAsync(
                session.Id,
                new ChatConfigurationSetting(optionId, value),
                ct);
            if (result.IsSuccess && SelectedSession?.Id == session.Id)
            {
                ReplaceConfigurationOptions(result.Value!);
            }
            else if (!result.IsSuccess)
            {
                ActionError = KitchenErrorFormatter.Format(result.Error!);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            ActionError = ex.Message;
        }
        finally
        {
            IsUpdatingConfiguration = false;
        }
    }

    public async Task RespondToPermissionAsync(
        ChatPermissionRequest request,
        string optionId,
        CancellationToken ct)
    {
        if (SelectedSession is not { } session)
        {
            return;
        }

        ActionError = null;
        var result = await _chat.RespondToPermissionAsync(
            session.Id,
            new ChatPermissionResponse(request.RequestId, optionId),
            ct);
        if (!result.IsSuccess)
        {
            ActionError = KitchenErrorFormatter.Format(result.Error!);
            return;
        }

        SelectedTranscript?.RemovePermission(request.RequestId);
        await RefreshSessionsAsync(session.OrderNumber, ct);
    }

    public void ToggleQuestionOption(ChatQuestionRequest request, string fieldId, string option)
    {
        var transcript = SelectedTranscript;
        if (transcript is null)
        {
            return;
        }

        transcript.ToggleQuestionOption(request, fieldId, option);
    }

    public async Task RespondToQuestionAsync(ChatQuestionRequest request, CancellationToken ct)
    {
        if (SelectedSession is not { } session || SelectedTranscript is not { } transcript)
        {
            return;
        }

        var answers = transcript.GetAnswers(request.RequestId);
        ActionError = null;
        var result = await _chat.RespondToQuestionAsync(
            session.Id,
            new ChatQuestionResponse(request.RequestId, answers),
            ct);
        if (!result.IsSuccess)
        {
            ActionError = KitchenErrorFormatter.Format(result.Error!);
            return;
        }

        transcript.RemoveQuestion(request.RequestId);
        await RefreshSessionsAsync(session.OrderNumber, ct);
    }

    private async Task PumpSessionEventsAsync(SessionSubscription subscription)
    {
        try
        {
            await foreach (var chatEvent in _chat.SubscribeAsync(
                               subscription.SessionId,
                               subscription.Cancellation.Token))
            {
                ApplyEvent(chatEvent);
            }
        }
        catch (OperationCanceledException) when (subscription.Cancellation.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            if (!_disposed && SelectedSession?.Id == subscription.SessionId)
            {
                ActionError = ex.Message;
            }
        }
    }

    private void ApplyEvent(ChatEvent chatEvent)
    {
        var transcript = GetTranscript(chatEvent.SessionId);
        if (!transcript.TryAcceptEvent(chatEvent))
        {
            return;
        }

        switch (chatEvent)
        {
            case ChatMessageChunk message:
                transcript.AppendMessage(message);
                break;
            case ChatToolActivity tool:
                transcript.UpsertTool(tool);
                break;
            case ChatPermissionRequest permission:
                transcript.UpsertPermission(permission);
                break;
            case ChatQuestionRequest question:
                transcript.UpsertQuestion(question);
                break;
            case ChatTurnChanged turn:
                transcript.AddTurn(turn);
                if (turn.Status != ChatTurnStatus.Started)
                {
                    transcript.MarkUserMessagesComplete();
                }

                break;
            case ChatSessionChanged changed:
                UpdateSessionFromEvent(changed);
                break;
        }

        if (SelectedSession?.Id == chatEvent.SessionId)
        {
            SelectedTranscript = transcript;
        }
    }

    private void UpdateSessionFromEvent(ChatSessionChanged changed)
    {
        var index = IndexOfSession(changed.SessionId);
        if (index < 0)
        {
            return;
        }

        var current = Sessions[index];
        var updated = current with
        {
            Title = changed.Title ?? current.Title,
            Capabilities = changed.Capabilities ?? current.Capabilities,
            Status = changed.Status ?? current.Status,
            UpdatedAt = changed.At
        };
        Sessions[index] = updated;
        if (changed.ConfigurationOptions is not null && SelectedSession?.Id == changed.SessionId)
        {
            ReplaceConfigurationOptions(changed.ConfigurationOptions);
        }

        if (SelectedSession?.Id == changed.SessionId)
        {
            SelectedSession = updated;
        }
    }

    private void ReplaceSessions(IReadOnlyList<ChatSessionSummary> sessions)
    {
        var selectedId = SelectedSession?.Id;
        Sessions.Clear();
        foreach (var session in sessions.OrderByDescending(item => item.UpdatedAt))
        {
            Sessions.Add(session);
        }

        SelectedSession = selectedId is null
            ? null
            : Sessions.FirstOrDefault(session => session.Id == selectedId);
        if (SelectedSession is null)
        {
            SelectedTranscript = null;
        }
    }

    private void AddOrReplaceSession(ChatSessionSummary session)
    {
        var index = IndexOfSession(session.Id);
        if (index < 0)
        {
            Sessions.Insert(0, session);
        }
        else
        {
            Sessions[index] = session;
        }

        if (SelectedSession?.Id == session.Id)
        {
            SelectedSession = session;
        }
    }

    private void ReplaceConfigurationOptions(IReadOnlyList<ChatConfigurationOption> options)
    {
        ConfigurationOptions.Clear();
        foreach (var option in options)
        {
            ConfigurationOptions.Add(option);
        }
    }

    private int IndexOfSession(string sessionId)
    {
        for (var index = 0; index < Sessions.Count; index++)
        {
            if (Sessions[index].Id == sessionId)
            {
                return index;
            }
        }

        return -1;
    }

    private ChatTranscript GetTranscript(string sessionId)
    {
        return _transcripts.GetOrAdd(sessionId, static _ => new ChatTranscript());
    }

    private static void RemoveOptimisticMessage(ChatTranscript? transcript, string? messageId)
    {
        if (transcript is not null && messageId is not null)
        {
            transcript.RemoveMessage(messageId);
        }
    }

    private async Task StopSubscriptionsAsync()
    {
        var subscriptions = _subscriptions.Values.ToArray();
        _subscriptions.Clear();
        foreach (var subscription in subscriptions)
        {
            await StopSubscriptionAsync(subscription);
        }
    }

    private async Task StopSubscriptionAsync(string sessionId)
    {
        if (_subscriptions.Remove(sessionId, out var subscription))
        {
            await StopSubscriptionAsync(subscription);
        }
    }

    private static async Task StopSubscriptionAsync(SessionSubscription subscription)
    {
        subscription.Cancellation.Cancel();
        try
        {
            await subscription.Pump;
        }
        finally
        {
            subscription.Cancellation.Dispose();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (Preparation is { } preparation)
        {
            Preparation = null;
            await _chat.CancelPreparationAsync(preparation.PreparationId, CancellationToken.None);
        }

        await StopSubscriptionsAsync();
    }

    private sealed class SessionSubscription(string sessionId)
    {
        public string SessionId { get; } = sessionId;

        public CancellationTokenSource Cancellation { get; } = new();

        public Task Pump { get; set; } = Task.CompletedTask;
    }
}

public sealed class ChatTranscript
{
    private const int MaxMessageCount = 256;
    private const int MaxMessageLength = 32 * 1024;
    private const int MaxRetainedEvents = 512;
    private readonly Queue<ChatEvent> _eventOrder = new();
    private readonly HashSet<ChatEvent> _seenEvents = [];

    public ObservableCollection<ChatTimelineItem> Messages { get; } = [];

    public ObservableCollection<ChatPermissionRequest> Permissions { get; } = [];

    public ObservableCollection<ChatQuestionView> Questions { get; } = [];

    public bool TryAcceptEvent(ChatEvent chatEvent)
    {
        if (!_seenEvents.Add(chatEvent))
        {
            return false;
        }

        _eventOrder.Enqueue(chatEvent);
        if (_eventOrder.Count > MaxRetainedEvents)
        {
            _seenEvents.Remove(_eventOrder.Dequeue());
        }

        return true;
    }

    public void AppendMessage(ChatMessageChunk chunk)
    {
        for (var index = 0; index < Messages.Count; index++)
        {
            if (Messages[index].Id == chunk.MessageId)
            {
                var current = Messages[index];
                Messages[index] = current with
                {
                    Text = BoundText(current.Text + chunk.Text),
                    IsPending = chunk.Role == ChatMessageRole.User && !chunk.IsComplete
                };
                return;
            }
        }

        if (chunk.Role == ChatMessageRole.User)
        {
            for (var index = 0; index < Messages.Count; index++)
            {
                var pending = Messages[index];
                if (pending.IsPending
                    && pending.Speaker == "You"
                    && pending.Text.StartsWith(chunk.Text, StringComparison.Ordinal))
                {
                    Messages[index] = pending with
                    {
                        Id = chunk.MessageId,
                        Text = BoundText(chunk.Text),
                        IsPending = !chunk.IsComplete
                    };
                    return;
                }
            }
        }

        AddMessage(new ChatTimelineItem(
            chunk.MessageId,
            chunk.Role == ChatMessageRole.User ? "You" : "Agent",
            BoundText(chunk.Text),
            null,
            false));
    }

    public string AddUserMessage(string text)
    {
        var id = $"user-{Guid.NewGuid():N}";
        AddMessage(new ChatTimelineItem(
            id,
            "You",
            BoundText(text),
            null,
            true));
        return id;
    }

    public void RemoveMessage(string id)
    {
        for (var index = Messages.Count - 1; index >= 0; index--)
        {
            if (Messages[index].Id == id)
            {
                Messages.RemoveAt(index);
            }
        }
    }

    public void MarkUserMessagesComplete()
    {
        for (var index = 0; index < Messages.Count; index++)
        {
            if (Messages[index].IsPending)
            {
                Messages[index] = Messages[index] with { IsPending = false };
            }
        }
    }

    public void UpsertTool(ChatToolActivity tool)
    {
        var id = $"tool-{tool.ToolCallId}";
        var previous = Messages.FirstOrDefault(item => item.Id == id)?.Tool;
        var boundedTool = tool with
        {
            Kind = tool.Kind ?? previous?.Kind,
            ToolName = BoundToolText(tool.ToolName) ?? previous?.ToolName,
            Title = BoundToolText(tool.Title) ?? previous?.Title,
            Summary = BoundToolText(tool.Summary) ?? previous?.Summary,
            DisplayContent = BoundToolText(tool.DisplayContent) ?? previous?.DisplayContent
        };
        var item = new ChatTimelineItem(
            id,
            "Tool",
            string.Join(Environment.NewLine, new[] { boundedTool.Summary, boundedTool.DisplayContent }
                .Where(text => !string.IsNullOrWhiteSpace(text))),
            boundedTool,
            false);
        UpsertMessage(item);
    }

    public void UpsertPermission(ChatPermissionRequest request)
    {
        for (var index = 0; index < Permissions.Count; index++)
        {
            if (Permissions[index].RequestId == request.RequestId)
            {
                Permissions[index] = request;
                return;
            }
        }

        Permissions.Add(request);
    }

    public void RemovePermission(string requestId)
    {
        for (var index = Permissions.Count - 1; index >= 0; index--)
        {
            if (Permissions[index].RequestId == requestId)
            {
                Permissions.RemoveAt(index);
            }
        }
    }

    public void UpsertQuestion(ChatQuestionRequest request)
    {
        for (var index = 0; index < Questions.Count; index++)
        {
            if (Questions[index].Request.RequestId == request.RequestId)
            {
                Questions[index] = Questions[index] with { Request = request };
                return;
            }
        }

        Questions.Add(new ChatQuestionView(
            request,
            ImmutableDictionary<string, IReadOnlyList<string>>.Empty));
    }

    public void ToggleQuestionOption(ChatQuestionRequest request, string fieldId, string option)
    {
        var index = -1;
        for (var itemIndex = 0; itemIndex < Questions.Count; itemIndex++)
        {
            if (Questions[itemIndex].Request.RequestId == request.RequestId)
            {
                index = itemIndex;
                break;
            }
        }

        if (index < 0)
        {
            return;
        }

        var question = Questions[index];
        var field = request.Fields.FirstOrDefault(item => item.Id == fieldId);
        if (field is null)
        {
            return;
        }

        var answers = question.Answers.ToDictionary(pair => pair.Key, pair => pair.Value);
        var selected = answers.TryGetValue(fieldId, out var current)
            ? current.ToList()
            : [];
        if (!field.AllowMultiple)
        {
            selected = [option];
        }
        else if (!selected.Remove(option))
        {
            selected.Add(option);
        }

        if (selected.Count == 0)
        {
            answers.Remove(fieldId);
        }
        else
        {
            answers[fieldId] = selected;
        }

        Questions[index] = question with { Answers = answers };
    }

    public IReadOnlyDictionary<string, IReadOnlyList<string>> GetAnswers(string requestId) =>
        Questions.FirstOrDefault(question => question.Request.RequestId == requestId)?.Answers
        ?? ImmutableDictionary<string, IReadOnlyList<string>>.Empty;

    public void RemoveQuestion(string requestId)
    {
        for (var index = Questions.Count - 1; index >= 0; index--)
        {
            if (Questions[index].Request.RequestId == requestId)
            {
                Questions.RemoveAt(index);
            }
        }
    }

    public void AddTurn(ChatTurnChanged turn)
    {
        var text = turn.Message ?? turn.Status switch
        {
            ChatTurnStatus.Started => "Turn started.",
            ChatTurnStatus.Completed => "Turn completed.",
            ChatTurnStatus.Cancelled => "Turn cancelled.",
            ChatTurnStatus.Failed => "Turn failed.",
            _ => "Turn updated."
        };
        UpsertMessage(new ChatTimelineItem(
            $"turn-{turn.At.UtcTicks}-{turn.Status}",
            "Status",
            BoundText(text),
            null,
            false));
    }

    private void UpsertMessage(ChatTimelineItem item)
    {
        for (var index = 0; index < Messages.Count; index++)
        {
            if (Messages[index].Id == item.Id)
            {
                Messages[index] = item;
                return;
            }
        }

        AddMessage(item);
    }

    private void AddMessage(ChatTimelineItem item)
    {
        Messages.Add(item);
        while (Messages.Count > MaxMessageCount)
        {
            Messages.RemoveAt(0);
        }
    }

    private static string BoundText(string? text) =>
        text is null || text.Length <= MaxMessageLength ? text ?? "" : text[..MaxMessageLength];

    private static string? BoundToolText(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : BoundText(text);
}
