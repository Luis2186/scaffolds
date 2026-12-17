// Template: Error + ErrorType + ValidationError.
// Drop into: src/{RootNamespace}.SharedKernel/Application/Result/
//
// Replace:
//   {RootNamespace} → e.g. MyApp

namespace {RootNamespace}.SharedKernel.Application.Result;

/// <summary>
/// Categorizes errors so they can be mapped to HTTP status codes
/// (or any other transport) without leaking domain details.
/// </summary>
public enum ErrorType
{
    Failure,        // generic; prefer a more specific type
    Validation,     // 400 Bad Request
    Unauthorized,   // 401
    Forbidden,      // 403
    NotFound,       // 404
    Conflict,       // 409
    Problem,        // 422 Unprocessable Entity
    RateLimited,    // 429
}

/// <summary>
/// A business or input error returned from a Handler.
/// <para><c>Code</c> is the stable, machine-readable identifier. Part of the API contract.</para>
/// <para><c>Description</c> is human-readable. Can be localized later.</para>
/// <para><c>Type</c> drives the HTTP status mapping in vsa-api.</para>
/// </summary>
public record Error(string Code, string Description, ErrorType Type)
{
    /// <summary>
    /// Sentinel used by Result.Success to mean "no error". Never returned to clients.
    /// </summary>
    public static readonly Error None = new(string.Empty, string.Empty, ErrorType.Failure);
}

/// <summary>
/// Multi-error wrapper used by the ValidationBehavior to surface every failing rule
/// in a single response.
/// </summary>
public sealed record ValidationError(IReadOnlyList<Error> Errors)
    : Error("Validation.MultipleErrors",
            "One or more validation errors occurred.",
            ErrorType.Validation);
