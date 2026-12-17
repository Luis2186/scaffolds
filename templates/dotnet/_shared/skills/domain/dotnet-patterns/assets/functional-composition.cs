// =============================================================================
// FUNCTIONAL COMPOSITION — Validation chains with Func[] arrays
// =============================================================================
// Use when: Replacing imperative if/else validation chains with composable,
// testable, extendable function arrays.
// =============================================================================

// --- 1. Value Object with Functional Validation ---

public sealed record Rut
{
    public string Value { get; }

    private Rut(string value) => Value = value;

    // Validation rules as composable Func[] array
    private static readonly Func<string, Result>[] Validations =
    [
        value => !string.IsNullOrWhiteSpace(value)
            ? Result.Success()
            : Result.Failure(RutErrors.Empty),

        value => value.Length == 12
            ? Result.Success()
            : Result.Failure(RutErrors.InvalidLength),

        value => value.All(char.IsDigit)
            ? Result.Success()
            : Result.Failure(RutErrors.MustBeNumeric),

        value => value[..2] != "00"
            ? Result.Success()
            : Result.Failure(RutErrors.InvalidPrefix),
    ];

    // Factory method: returns first failure or success
    public static Result<Rut> Create(string value)
    {
        var firstFailure = Validations
            .Select(validate => validate(value))
            .FirstOrDefault(result => result.IsFailure);

        return firstFailure is not null
            ? Result<Rut>.Failure(firstFailure.Error)
            : Result<Rut>.Success(new Rut(value));
    }

    // Alternative: collect ALL errors
    public static Result<Rut> CreateWithAllErrors(string value)
    {
        var errors = Validations
            .Select(validate => validate(value))
            .Where(result => result.IsFailure)
            .Select(result => result.Error)
            .ToArray();

        return errors.Length > 0
            ? Result<Rut>.Failure(new ValidationError(errors))
            : Result<Rut>.Success(new Rut(value));
    }
}

public static class RutErrors
{
    public static readonly Error Empty = new("Rut.Empty", "El RUT es obligatorio.");
    public static readonly Error InvalidLength = new("Rut.InvalidLength", "El RUT debe tener 12 digitos.");
    public static readonly Error MustBeNumeric = new("Rut.MustBeNumeric", "El RUT debe contener solo numeros.");
    public static readonly Error InvalidPrefix = new("Rut.InvalidPrefix", "El RUT no puede comenzar con 00.");
}

// --- 2. Email Value Object ---

public sealed record Email
{
    public string Value { get; }

    private Email(string value) => Value = value;

    private static readonly Func<string, Result>[] Validations =
    [
        value => !string.IsNullOrWhiteSpace(value)
            ? Result.Success()
            : Result.Failure(EmailErrors.Empty),

        value => value.Length <= 320
            ? Result.Success()
            : Result.Failure(EmailErrors.TooLong),

        value => value.Split('@') is { Length: 2 } parts
                 && parts[0].Length > 0
                 && parts[1].Length > 0
            ? Result.Success()
            : Result.Failure(EmailErrors.InvalidFormat),

        value => value.Split('@')[1].Contains('.')
            ? Result.Success()
            : Result.Failure(EmailErrors.InvalidDomain),
    ];

    public static Result<Email> Create(string value)
    {
        value = value?.Trim().ToLowerInvariant() ?? string.Empty;

        var firstFailure = Validations
            .Select(validate => validate(value))
            .FirstOrDefault(r => r.IsFailure);

        return firstFailure is not null
            ? Result<Email>.Failure(firstFailure.Error)
            : Result<Email>.Success(new Email(value));
    }
}

// --- 3. CI (Cedula de Identidad) Value Object ---

public sealed record CedulaIdentidad
{
    public string Value { get; }

    private CedulaIdentidad(string value) => Value = value;

    private static readonly Func<string, Result>[] Validations =
    [
        value => !string.IsNullOrWhiteSpace(value)
            ? Result.Success()
            : Result.Failure(CIErrors.Empty),

        value => value.Length is >= 6 and <= 8
            ? Result.Success()
            : Result.Failure(CIErrors.InvalidLength),

        value => value.All(char.IsDigit)
            ? Result.Success()
            : Result.Failure(CIErrors.MustBeNumeric),

        value => ValidarDigitoVerificador(value)
            ? Result.Success()
            : Result.Failure(CIErrors.InvalidCheckDigit),
    ];

    public static Result<CedulaIdentidad> Create(string value)
    {
        // Normalize: remove dots and dashes
        value = value?.Replace(".", "").Replace("-", "").Trim() ?? string.Empty;

        var firstFailure = Validations
            .Select(validate => validate(value))
            .FirstOrDefault(r => r.IsFailure);

        return firstFailure is not null
            ? Result<CedulaIdentidad>.Failure(firstFailure.Error)
            : Result<CedulaIdentidad>.Success(new CedulaIdentidad(value));
    }

    // Algoritmo de validacion de CI uruguaya
    private static bool ValidarDigitoVerificador(string ci)
    {
        if (ci.Length < 7) return true; // Skip for short CIs (legacy)

        var padded = ci.PadLeft(8, '0');
        int[] multiplicadores = [2, 9, 8, 7, 6, 3, 4];
        var suma = multiplicadores
            .Select((mult, i) => (padded[i] - '0') * mult)
            .Sum();

        var digitoEsperado = (10 - (suma % 10)) % 10;
        var digitoActual = padded[7] - '0';

        return digitoActual == digitoEsperado;
    }
}

// --- 4. Composable Business Rule Validation ---

// For complex cross-entity validation, compose rules at the use case level:

public static class ControlValidationRules
{
    // Rules for executing a control
    public static Func<ControlExecutionContext, Result>[] EjecucionRules =>
    [
        ctx => ctx.Periodo.EstaAbierto
            ? Result.Success()
            : Result.Failure(ControlErrors.PeriodoCerrado),

        ctx => ctx.PersonaActiva
            ? Result.Success()
            : Result.Failure(ControlErrors.PersonaNoActiva),

        ctx => ctx.ControlAsignadoAUnidad
            ? Result.Success()
            : Result.Failure(ControlErrors.ControlNoAsignado),

        ctx => !ctx.YaEjecutado
            ? Result.Success()
            : Result.Failure(ControlErrors.YaEjecutado),
    ];

    public static Result ValidarEjecucion(ControlExecutionContext ctx)
    {
        var errors = EjecucionRules
            .Select(rule => rule(ctx))
            .Where(r => r.IsFailure)
            .Select(r => r.Error)
            .ToArray();

        return errors.Length > 0
            ? Result.Failure(new ValidationError(errors))
            : Result.Success();
    }
}

public record ControlExecutionContext(
    PeriodoInfo Periodo,
    bool PersonaActiva,
    bool ControlAsignadoAUnidad,
    bool YaEjecutado);

// Usage in handler:
var validationResult = ControlValidationRules.ValidarEjecucion(context);
if (validationResult.IsFailure)
    return validationResult;
