namespace CodeKitchen.Contracts.Common;

public sealed class Result
{
    private Result(bool isSuccess, KitchenError? error)
    {
        IsSuccess = isSuccess;
        Error = error;
    }

    public bool IsSuccess { get; }

    public KitchenError? Error { get; }

    public static Result Ok() => new(true, null);

    public static Result Fail(KitchenError error) => new(false, error);

    public static Result Fail(KitchenErrorCode code, string message, string? detail = null, string? hint = null, long? operationId = null) =>
        new(false, new KitchenError(code, message, detail, hint, operationId));
}

public sealed class Result<T>
{
    private Result(bool isSuccess, T? value, KitchenError? error)
    {
        IsSuccess = isSuccess;
        Value = value;
        Error = error;
    }

    public bool IsSuccess { get; }

    public T? Value { get; }

    public KitchenError? Error { get; }

    public static Result<T> Ok(T value) => new(true, value, null);

    public static Result<T> Fail(KitchenError error) => new(false, default, error);

    public static Result<T> Fail(KitchenErrorCode code, string message, string? detail = null, string? hint = null, long? operationId = null) =>
        new(false, default, new KitchenError(code, message, detail, hint, operationId));
}
