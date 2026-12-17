namespace ResultsNamespace;

/// <summary>The category decides the HTTP status; see <c>ResultExtensions</c>.</summary>
public enum ErrorType
{
    Failure,
    Validation,
    NotFound,
    Conflict,
}

/// <summary>An expected failure. <paramref name="Code"/> is part of the API contract.</summary>
public record Error(string Code, string Description, ErrorType Type, string? PropertyName = null)
{
    public static readonly Error None = new(string.Empty, string.Empty, ErrorType.Failure);
}

/// <summary>Every validation failure of one request.</summary>
public sealed record ValidationError(IReadOnlyList<Error> Errors)
    : Error("Validation.Failed", "One or more validation errors occurred.", ErrorType.Validation);
