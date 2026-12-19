using System.Collections.ObjectModel;
using System.Collections.Concurrent;

namespace CodeKitchen.FE.State;

public abstract record ChatTimelineItem(string Id, DateTimeOffset At);

public sealed record ChatTextItem(
    string Id,
    DateTimeOffset At,
    ChatMessageRole Role,
    string SpeakerName,
    string Text,
    bool IsPending,
    bool IsComplete) : ChatTimelineItem(Id, At);

public sealed record ChatToolItem(string Id, DateTimeOffset At, ChatToolActivity Activity)
    : ChatTimelineItem(Id, At);

public sealed record ChatTurnItem(
    string Id,
    DateTimeOffset At,
    ChatTurnStatus Status,
    string? Message) : ChatTimelineItem(Id, At);

public enum ChatRequestState
{
    Pending,
    Submitting,
    Resolved,
    CapabilityOff
}

public sealed record ChatPermissionItem(
    string Id,
    DateTimeOffset At,
    string Title,
    string? Description,
    IReadOnlyList<ChatPermissionOption> Options,
    ChatRequestState State,
    string? ResolvedOptionLabel,
    string? ErrorText) : ChatTimelineItem(Id, At);

public sealed record ChatQuestionItem(
    string Id,
    DateTimeOffset At,
    string Title,
    IReadOnlyList<ChatQuestionField> Fields,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Selections,
    ChatRequestState State,
    IReadOnlyDictionary<string, IReadOnlyList<string>>? ResolvedAnswers,
    string? ErrorText) : ChatTimelineItem(Id, At);

[QuickRefs("""
    long? OrderNumber;
    bool CanCreateSessions;
    bool IsLoading;
    bool IsOpeningSession;
    bool IsPreparingSession;
    bool IsSending;
    string? ApplyingConfigurationId;
    string? FailedConfigurationId;
    string PromptDraft = "";
    string? ErrorMessage;
    string? ActionError;
    string? ComposerError;
    string? ConfigurationError;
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
    private readonly Dictionary<string, string> _draftsBySession = new(StringComparer.Ordinal);
    private long _loadGeneration;
    private long _configurationGeneration;
    private bool _disposed;

    public OrderChatState(IChatApi chat, IAgentProfilesApi profilesApi)
    {
        _chat = chat;
        _profilesApi = profilesApi;
    }

    public ObservableCollection<AgentProfile> Profiles { get; } = [];

    public ObservableCollection<ChatSessionSummary> Sessions { get; } = [];

    public event Action? SessionsChanged;

    public ObservableCollection<ChatConfigurationOption> ConfigurationOptions { get; } = [];

    public ChatSessionPreparation? Preparation { get; private set; }

    public ChatComposerDisabledReason ComposerDisabledReason => ChatComposerPresentation.ComposerReason(
        SelectedSession?.Status,
        CanCreateSessions,
        IsSending);

    public bool CanSendPrompt => ChatComposerPresentation.IsComposerEnabled(ComposerDisabledReason);

    public bool CanCancelTurn => SelectedSession is
        { Capabilities.TurnCancellation: true, Status: ChatSessionStatus.Working or ChatSessionStatus.NeedsPermission };

    public ChatStopPresentation StopPresentation => ChatComposerPresentation.StopPresentation(
        SelectedSession?.Capabilities,
        SelectedSession?.Status);

    public async Task LoadOrderAsync(long orderNumber, bool canCreateSessions, CancellationToken ct)
    {
        var generation = Interlocked.Increment(ref _loadGeneration);
        ResetConfigurationUpdate();
        var orderChanged = OrderNumber != orderNumber;
        if (orderChanged || !canCreateSessions)
        {
            await StopSubscriptionsAsync();
        }

        if (orderChanged)
        {
            _transcripts.Clear();
            _draftsBySession.Clear();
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
        ComposerError = null;
        ConfigurationError = null;
        if (!canCreateSessions)
        {
            _transcripts.Clear();
            _draftsBySession.Clear();
            Sessions.Clear();
            Profiles.Clear();
            SelectedSession = null;
            SelectedTranscript = null;
            SelectedProfile = null;
            PromptDraft = "";
            ConfigurationOptions.Clear();
            IsLoading = false;
            return;
        }

        try
        {
            var sessionsTask = _chat.ListSessionsAsync(orderNumber, ct);
            var profilesTask = _profilesApi.ListAsync(ct);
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
            SaveDraftForSelected();
            SelectedSession = null;
            SelectedTranscript = null;
            PromptDraft = "";
            ConfigurationOptions.Clear();
            ErrorMessage = null;
            ActionError = null;
            ComposerError = null;
            ResetConfigurationUpdate();
            return;
        }

        if (SelectedSession is { } previous && previous.Id != sessionId)
        {
            SaveDraftForSelected();
            PromptDraft = _draftsBySession.GetValueOrDefault(sessionId, "");
            await StopSubscriptionAsync(previous.Id);
            ConfigurationOptions.Clear();
            ResetConfigurationUpdate();
        }
        else if (session.Status is ChatSessionStatus.Unavailable or ChatSessionStatus.Interrupted)
        {
            await StopSubscriptionAsync(sessionId);
            ConfigurationOptions.Clear();
            ResetConfigurationUpdate();
        }

        SelectedSession = session;
        SelectedTranscript = GetTranscript(session.Id);
        ErrorMessage = null;
        ActionError = null;
        ComposerError = null;
        ConfigurationError = null;
        FailedConfigurationId = null;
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
                var refreshedSession = refreshed.Value!;
                AddOrReplaceSession(refreshedSession);
                SelectedSession = refreshedSession;
                SelectedTranscript = GetTranscript(refreshedSession.Id);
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

    private void SaveDraftForSelected()
    {
        if (SelectedSession is { } current)
        {
            _draftsBySession[current.Id] = PromptDraft;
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
            ComposerError = "Enter a message before sending.";
            return false;
        }

        IsSending = true;
        ComposerError = null;
        var transcript = SelectedTranscript;
        var optimisticMessageId = transcript?.AddUserMessage(text);
        try
        {
            var result = await _chat.SendPromptAsync(new ChatPromptRequest(session.Id, text), ct);
            if (!result.IsSuccess)
            {
                RemoveOptimisticMessage(transcript, optimisticMessageId);
                ComposerError = KitchenErrorFormatter.Format(result.Error!);
                return false;
            }

            _draftsBySession.Remove(session.Id);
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
            ComposerError = ex.Message;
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

        ComposerError = null;
        var result = await _chat.CancelTurnAsync(session.Id, ct);
        if (!result.IsSuccess)
        {
            ComposerError = KitchenErrorFormatter.Format(result.Error!);
        }
    }

    public async Task<bool> SetConfigurationOptionAsync(
        string optionId,
        string value,
        CancellationToken ct)
    {
        if (SelectedSession is not { } session
            || !session.Capabilities.AgentConfigurationOptions
            || ApplyingConfigurationId is not null)
        {
            return false;
        }

        var currentOption = ConfigurationOptions.FirstOrDefault(option => option.Id == optionId);
        if (currentOption?.CurrentValue == value)
        {
            ConfigurationError = null;
            FailedConfigurationId = null;
            return true;
        }

        var generation = Interlocked.Increment(ref _configurationGeneration);
        ApplyingConfigurationId = optionId;
        ConfigurationError = null;
        FailedConfigurationId = null;
        try
        {
            var result = await _chat.SetConfigurationOptionAsync(
                session.Id,
                new ChatConfigurationSetting(optionId, value),
                ct);
            if (generation != Volatile.Read(ref _configurationGeneration)
                || SelectedSession?.Id != session.Id)
            {
                return false;
            }

            if (!result.IsSuccess)
            {
                ConfigurationError = KitchenErrorFormatter.Format(result.Error!);
                FailedConfigurationId = optionId;
                return false;
            }

            ReplaceConfigurationOptions(result.Value!);
            return true;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            if (generation == Volatile.Read(ref _configurationGeneration)
                && SelectedSession?.Id == session.Id)
            {
                ConfigurationError = ex.Message;
                FailedConfigurationId = optionId;
            }

            return false;
        }
        finally
        {
            if (generation == Volatile.Read(ref _configurationGeneration))
            {
                ApplyingConfigurationId = null;
            }
        }
    }

    private void ResetConfigurationUpdate()
    {
        Interlocked.Increment(ref _configurationGeneration);
        ApplyingConfigurationId = null;
        FailedConfigurationId = null;
        ConfigurationError = null;
    }

    public Task RespondToPermissionAsync(ChatPermissionRequest request, string optionId, CancellationToken ct) =>
        RespondToPermissionAsync(request.RequestId, optionId, ct);

    public async Task RespondToPermissionAsync(string requestId, string optionId, CancellationToken ct)
    {
        if (SelectedSession is not { } session || SelectedTranscript is not { } transcript)
        {
            return;
        }

        var item = transcript.FindPermission(requestId);
        var label = item?.Options.FirstOrDefault(option => option.Id == optionId)?.Label ?? optionId;
        transcript.BeginResolvePermission(requestId);
        try
        {
            var result = await _chat.RespondToPermissionAsync(
                session.Id,
                new ChatPermissionResponse(requestId, optionId),
                ct);
            if (!result.IsSuccess)
            {
                transcript.FailPermission(requestId, KitchenErrorFormatter.Format(result.Error!));
                return;
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            transcript.FailPermission(requestId, "The permission answer was cancelled.");
            throw;
        }
        catch (Exception ex)
        {
            transcript.FailPermission(requestId, ex.Message);
            return;
        }

        transcript.ResolvePermission(requestId, label);
        await RefreshSessionsAsync(session.OrderNumber, ct);
    }

    public void ToggleQuestionOption(ChatQuestionRequest request, string fieldId, string option) =>
        ToggleQuestionOption(request.RequestId, fieldId, option);

    public void ToggleQuestionOption(string requestId, string fieldId, string option)
    {
        SelectedTranscript?.ToggleQuestionOption(requestId, fieldId, option);
    }

    public Task RespondToQuestionAsync(ChatQuestionRequest request, CancellationToken ct) =>
        RespondToQuestionAsync(request.RequestId, ct);

    public async Task RespondToQuestionAsync(string requestId, CancellationToken ct)
    {
        if (SelectedSession is not { } session || SelectedTranscript is not { } transcript)
        {
            return;
        }

        if (!transcript.HasCompleteAnswers(requestId))
        {
            transcript.FailQuestion(requestId, "Answer every question to continue.");
            return;
        }

        var answers = transcript.GetAnswers(requestId);
        transcript.BeginResolveQuestion(requestId);
        try
        {
            var result = await _chat.RespondToQuestionAsync(
                session.Id,
                new ChatQuestionResponse(requestId, answers),
                ct);
            if (!result.IsSuccess)
            {
                transcript.FailQuestion(requestId, KitchenErrorFormatter.Format(result.Error!));
                return;
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            transcript.FailQuestion(requestId, "The answer was cancelled.");
            throw;
        }
        catch (Exception ex)
        {
            transcript.FailQuestion(requestId, ex.Message);
            return;
        }

        transcript.ResolveQuestion(requestId, answers);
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
                ErrorMessage = ex.Message;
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
            GetTranscript(updated.Id).AgentName = updated.AgentProfileName;
        }

        SessionsChanged?.Invoke();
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
        else
        {
            GetTranscript(SelectedSession.Id).AgentName = SelectedSession.AgentProfileName;
        }

        SessionsChanged?.Invoke();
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

        GetTranscript(session.Id).AgentName = session.AgentProfileName;
        SessionsChanged?.Invoke();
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
        var transcript = _transcripts.GetOrAdd(sessionId, static _ => new ChatTranscript());
        var session = Sessions.FirstOrDefault(item => item.Id == sessionId);
        if (session is not null)
        {
            transcript.AgentName = session.AgentProfileName;
        }

        return transcript;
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
    private const int MaxItemCount = 256;
    private const int MaxMessageLength = 32 * 1024;
    private const int MaxRetainedEvents = 512;
    private readonly Queue<ChatEvent> _eventOrder = new();
    private readonly HashSet<ChatEvent> _seenEvents = [];

    public ObservableCollection<ChatTimelineItem> Items { get; } = [];

    public bool IsTruncated { get; private set; }

    public string AgentName { get; set; } = "Agent";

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
        for (var index = 0; index < Items.Count; index++)
        {
            if (Items[index] is ChatTextItem current && current.Id == chunk.MessageId)
            {
                Items[index] = current with
                {
                    At = chunk.At,
                    Text = BoundText(current.Text + chunk.Text),
                    IsComplete = chunk.IsComplete,
                    IsPending = chunk.Role == ChatMessageRole.User && !chunk.IsComplete
                };
                return;
            }
        }

        if (chunk.Role == ChatMessageRole.User && chunk.Text.Length > 0)
        {
            for (var index = 0; index < Items.Count; index++)
            {
                if (Items[index] is ChatTextItem pending
                    && pending.IsPending
                    && pending.Role == ChatMessageRole.User
                    && pending.Text.StartsWith(chunk.Text, StringComparison.Ordinal))
                {
                    Items[index] = pending with
                    {
                        Id = chunk.MessageId,
                        At = chunk.At,
                        Text = BoundText(chunk.Text),
                        IsComplete = chunk.IsComplete,
                        IsPending = !chunk.IsComplete
                    };
                    return;
                }
            }
        }

        AddItem(new ChatTextItem(
            chunk.MessageId,
            chunk.At,
            chunk.Role,
            chunk.Role == ChatMessageRole.User ? "You" : AgentName,
            BoundText(chunk.Text),
            false,
            chunk.IsComplete));
    }

    public string AddUserMessage(string text)
    {
        var id = $"user-{Guid.NewGuid():N}";
        AddItem(new ChatTextItem(
            id,
            DateTimeOffset.UtcNow,
            ChatMessageRole.User,
            "You",
            BoundText(text),
            true,
            false));
        return id;
    }

    public void RemoveMessage(string id)
    {
        for (var index = Items.Count - 1; index >= 0; index--)
        {
            if (Items[index].Id == id)
            {
                Items.RemoveAt(index);
            }
        }
    }

    public void MarkUserMessagesComplete()
    {
        for (var index = 0; index < Items.Count; index++)
        {
            if (Items[index] is ChatTextItem current && current.IsPending)
            {
                Items[index] = current with { IsPending = false };
            }
        }
    }

    public void UpsertTool(ChatToolActivity tool)
    {
        var id = $"tool-{tool.ToolCallId}";
        var previous = Items.OfType<ChatToolItem>().FirstOrDefault(item => item.Id == id)?.Activity;
        var boundedTool = tool with
        {
            Kind = tool.Kind ?? previous?.Kind,
            ToolName = BoundToolText(tool.ToolName) ?? previous?.ToolName,
            Title = BoundToolText(tool.Title) ?? previous?.Title,
            Summary = BoundToolText(tool.Summary) ?? previous?.Summary,
            DisplayContent = BoundToolText(tool.DisplayContent) ?? previous?.DisplayContent
        };
        UpsertItem(new ChatToolItem(id, tool.At, boundedTool));
    }

    public void UpsertPermission(ChatPermissionRequest request)
    {
        var existing = FindPermission(request.RequestId);
        var item = new ChatPermissionItem(
            request.RequestId,
            request.At,
            request.Title,
            request.Description,
            request.Options,
            existing?.State == ChatRequestState.Resolved ? ChatRequestState.Resolved : ChatRequestState.Pending,
            existing?.ResolvedOptionLabel,
            existing?.ErrorText);
        UpsertItem(item);
    }

    public ChatPermissionItem? FindPermission(string requestId) =>
        Items.OfType<ChatPermissionItem>().FirstOrDefault(item => item.Id == requestId);

    public void BeginResolvePermission(string requestId) =>
        ReplacePermission(requestId, item => item with { State = ChatRequestState.Submitting, ErrorText = null });

    public void FailPermission(string requestId, string? errorText) =>
        ReplacePermission(requestId, item => item with { State = ChatRequestState.Pending, ErrorText = errorText });

    public void ResolvePermission(string requestId, string? resolvedOptionLabel) =>
        ReplacePermission(requestId, item => item with
        {
            State = ChatRequestState.Resolved,
            ResolvedOptionLabel = resolvedOptionLabel,
            ErrorText = null
        });

    public void UpsertQuestion(ChatQuestionRequest request)
    {
        var existing = FindQuestion(request.RequestId);
        var item = new ChatQuestionItem(
            request.RequestId,
            request.At,
            request.Title,
            request.Fields,
            existing?.Selections ?? new Dictionary<string, IReadOnlyList<string>>(),
            existing is { State: ChatRequestState.Resolved } ? ChatRequestState.Resolved : ChatRequestState.Pending,
            existing?.ResolvedAnswers,
            existing?.ErrorText);
        UpsertItem(item);
    }

    public ChatQuestionItem? FindQuestion(string requestId) =>
        Items.OfType<ChatQuestionItem>().FirstOrDefault(item => item.Id == requestId);

    public void ToggleQuestionOption(ChatQuestionRequest request, string fieldId, string option) =>
        ToggleQuestionOption(request.RequestId, fieldId, option);

    public void ToggleQuestionOption(string requestId, string fieldId, string option)
    {
        var index = IndexOf(requestId);
        if (index < 0 || Items[index] is not ChatQuestionItem question)
        {
            return;
        }

        var field = question.Fields.FirstOrDefault(item => item.Id == fieldId);
        if (field is null)
        {
            return;
        }

        var answers = question.Selections.ToDictionary(pair => pair.Key, pair => pair.Value);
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

        Items[index] = question with { Selections = answers, ErrorText = null };
    }

    public IReadOnlyDictionary<string, IReadOnlyList<string>> GetAnswers(string requestId) =>
        FindQuestion(requestId)?.Selections ?? new Dictionary<string, IReadOnlyList<string>>();

    public bool HasCompleteAnswers(string requestId)
    {
        var question = FindQuestion(requestId);
        return question is not null
            && question.Fields.Count > 0
            && question.Fields.All(field =>
                question.Selections.TryGetValue(field.Id, out var selected) && selected.Count > 0);
    }

    public void BeginResolveQuestion(string requestId) =>
        ReplaceQuestion(requestId, item => item with { State = ChatRequestState.Submitting, ErrorText = null });

    public void FailQuestion(string requestId, string? errorText) =>
        ReplaceQuestion(requestId, item => item with { State = ChatRequestState.Pending, ErrorText = errorText });

    public void ResolveQuestion(
        string requestId,
        IReadOnlyDictionary<string, IReadOnlyList<string>> answers) =>
        ReplaceQuestion(requestId, item => item with
        {
            State = ChatRequestState.Resolved,
            ResolvedAnswers = answers.ToDictionary(pair => pair.Key, pair => pair.Value),
            ErrorText = null
        });

    public void AddTurn(ChatTurnChanged turn)
    {
        UpsertItem(new ChatTurnItem(
            $"turn-{turn.At.UtcTicks}-{turn.Status}",
            turn.At,
            turn.Status,
            turn.Message is null ? null : BoundText(turn.Message)));
    }

    private void ReplacePermission(string requestId, Func<ChatPermissionItem, ChatPermissionItem> replace)
    {
        var index = IndexOf(requestId);
        if (index >= 0 && Items[index] is ChatPermissionItem item)
        {
            Items[index] = replace(item);
        }
    }

    private void ReplaceQuestion(string requestId, Func<ChatQuestionItem, ChatQuestionItem> replace)
    {
        var index = IndexOf(requestId);
        if (index >= 0 && Items[index] is ChatQuestionItem item)
        {
            Items[index] = replace(item);
        }
    }

    private int IndexOf(string id)
    {
        for (var index = 0; index < Items.Count; index++)
        {
            if (Items[index].Id == id)
            {
                return index;
            }
        }

        return -1;
    }

    private void UpsertItem(ChatTimelineItem item)
    {
        var index = IndexOf(item.Id);
        if (index >= 0)
        {
            Items[index] = item;
            return;
        }

        AddItem(item);
    }

    private void AddItem(ChatTimelineItem item)
    {
        Items.Add(item);
        while (Items.Count > MaxItemCount)
        {
            Items.RemoveAt(0);
            IsTruncated = true;
        }
    }

    private static string BoundText(string? text) =>
        text is null || text.Length <= MaxMessageLength ? text ?? "" : text[..MaxMessageLength];

    private static string? BoundToolText(string? text) =>
        string.IsNullOrWhiteSpace(text) ? null : BoundText(text);
}
