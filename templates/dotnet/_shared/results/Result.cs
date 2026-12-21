namespace ResultsNamespace;

/// <summary>
/// The outcome of an operation that can fail for an expected reason.
/// Use it for business failures; let exceptions signal bugs and broken infrastructure.
/// </summary>
public class Result
{
    protected Result(Error error) => Error = error;

    public Error Error { get; }

    public bool IsSuccess => Error == Error.None;

    public bool IsFailure => !IsSuccess;

    public static Result Success() => new(Error.None);

    public static Result Failure(Error error)
    {
        Error failure = RequireFailure(error);
        return new(failure);
    }

    public static implicit operator Result(Error error) => Failure(error);

    private protected static Error RequireFailure(Error error) =>
        error == Error.None
            ? throw new ArgumentException("A failed result needs an error.", nameof(error))
            : error;
}

/// <summary>A <see cref="Result"/> that carries a value when it succeeds.</summary>
public sealed class Result<TValue> : Result
{
    private readonly TValue? _value;

    private Result(TValue value) : base(Error.None) => _value = value;

    private Result(Error error) : base(error)
    {
    }

    public TValue Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException("A failed result has no value.");

    public static implicit operator Result<TValue>(TValue value) => new(value);

    public static implicit operator Result<TValue>(Error error)
    {
        Error failure = RequireFailure(error);
        return new(failure);
    }
}
