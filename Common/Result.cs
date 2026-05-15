namespace WindowsWebServiceManager.Common;

using System;

/// <summary>
/// Represents a result of an operation that can succeed or fail.
/// Implements the Result pattern for better error handling.
/// </summary>
public abstract record Result<T>
{
    public sealed record Success(T Value) : Result<T>;

    public sealed record Failure(Exception Exception, string Message) : Result<T>;

    public TResult Match<TResult>(
        Func<T, TResult> onSuccess,
        Func<Exception, string, TResult> onFailure) =>
        this switch
        {
            Success success => onSuccess(success.Value),
            Failure failure => onFailure(failure.Exception, failure.Message),
            _ => throw new InvalidOperationException("Unknown result type")
        };

    public void Tap(
        Action<T> onSuccess,
        Action<Exception, string>? onFailure = null)
    {
        switch (this)
        {
            case Success success:
                onSuccess(success.Value);
                break;
            case Failure failure:
                onFailure?.Invoke(failure.Exception, failure.Message);
                break;
        }
    }

    public Result<TNext> Bind<TNext>(
        Func<T, Result<TNext>> onSuccess) =>
        this switch
        {
            Success success => onSuccess(success.Value),
            Failure failure => new Result<TNext>.Failure(failure.Exception, failure.Message),
            _ => throw new InvalidOperationException("Unknown result type")
        };
}

/// <summary>
/// Non-generic result for operations that do not return a value.
/// </summary>
public abstract record Result
{
    public sealed record Success : Result;

    public sealed record Failure(Exception Exception, string Message) : Result;

    public static Result Ok() => new Success();
    public static Result Fail(Exception ex, string message) => new Failure(ex, message);
    public static Result Fail(string message) => new Failure(new InvalidOperationException(message), message);

    public bool IsSuccess => this is Success;
    public bool IsFailure => this is Failure;

    public TResult Match<TResult>(
        Func<TResult> onSuccess,
        Func<Exception, string, TResult> onFailure) =>
        this switch
        {
            Success => onSuccess(),
            Failure failure => onFailure(failure.Exception, failure.Message),
            _ => throw new InvalidOperationException("Unknown result type")
        };
}
