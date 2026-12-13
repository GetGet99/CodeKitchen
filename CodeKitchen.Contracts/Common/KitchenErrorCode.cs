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
    OperationFailed,
    Unexpected
}
