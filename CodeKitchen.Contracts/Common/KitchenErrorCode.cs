namespace CodeKitchen.Contracts.Common;

public enum KitchenErrorCode
{
    NotAGitRepository,
    GitNotFound,
    BaseRefNotFound,
    BranchAlreadyCheckedOut,
    BenchLimitReached,
    NoBenchAvailable,
    BenchMissing,
    BenchDirty,
    BenchBusy,
    OrderNotFound,
    InvalidOrderState,
    BenchNotClean,
    WrongBranchCheckedOut,
    GitOperationInProgress,
    KitchenLocked,
    SetupRequired,
    AgentProfileInvalid,
    AgentProfileNotFound,
    AgentUnavailable,
    AgentStartupFailed,
    AgentAuthenticationRequired,
    ChatSessionNotFound,
    ChatSessionUnavailable,
    ChatCapabilityUnsupported,
    ChatLifecycleBlocked,
    OperationFailed,
    Unexpected
}
