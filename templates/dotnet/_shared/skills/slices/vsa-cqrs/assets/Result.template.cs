// Template: Result + Result<T>.
// Drop into: src/{RootNamespace}.SharedKernel/Application/Result/
//
// Replace:
//   {RootNamespace} → e.g. MyApp
//
// Two files in one — split as you copy.

namespace {RootNamespace}.SharedKernel.Application.Result;

// =====================================================================================
// IResult — common surface used by pipeline behaviors that need to inspect Result
// without knowing the closed type.
// =====================================================================================

public interface IResult
{
    bool IsSuccess { get; }
    bool IsFailure { get; }
    Error Error { get; }
}

// =====================================================================================
// Result — non-generic. For commands with no return value.
// =====================================================================================

public readonly struct Result : IResult
{
    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public Error Error { get; }

    private Result(bool isSuccess, Error error)
    {
        if (isSuccess && error != Error.None)
            throw new InvalidOperationException("Successful result cannot carry an error.");
        if (!isSuccess && error == Error.None)
            throw new InvalidOperationException("Failed result must carry an error.");

        IsSuccess = isSuccess;
        Error = error;
    }

    public static Result Success() => new(true, Error.None);
    public static Result Failure(Error error) => new(false, error);

    // Implicit conversion: `return someError;` becomes Result.Failure(someError)
    public static implicit operator Result(Error error) => Failure(error);
}

// =====================================================================================
// Result<TValue> — generic. For commands and queries that return a value.
// =====================================================================================

public readonly struct Result<TValue> : IResult
{
    private readonly TValue _value;

    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public Error Error { get; }

    /// <summary>
    /// The success value. Throws if accessed when IsFailure.
    /// Use pattern-match or IsSuccess check before reading.
    /// </summary>
    public TValue Value =>
        IsSuccess
            ? _value
            : throw new InvalidOperationException("Cannot access Value of a failed Result.");

    private Result(TValue value, bool isSuccess, Error error)
    {
        if (isSuccess && error != Error.None)
            throw new InvalidOperationException("Successful result cannot carry an error.");
        if (!isSuccess && error == Error.None)
            throw new InvalidOperationException("Failed result must carry an error.");

        _value = value;
        IsSuccess = isSuccess;
        Error = error;
    }

    public static Result<TValue> Success(TValue value) => new(value, true, Error.None);
    public static Result<TValue> Failure(Error error) => new(default!, false, error);

    // Implicit conversion: `return someValue;` becomes Result<T>.Success(someValue)
    public static implicit operator Result<TValue>(TValue value) => Success(value);

    // Implicit conversion: `return someError;` becomes Result<T>.Failure(someError)
    public static implicit operator Result<TValue>(Error error) => Failure(error);

    /// <summary>
    /// Pattern-match the result. Use this in controllers and tests instead of
    /// branching on IsSuccess.
    /// </summary>
    public TOut Match<TOut>(Func<TValue, TOut> onSuccess, Func<Error, TOut> onFailure)
        => IsSuccess ? onSuccess(_value) : onFailure(Error);
}
