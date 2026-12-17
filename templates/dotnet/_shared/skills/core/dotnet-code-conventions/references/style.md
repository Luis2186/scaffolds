# Style

C# 12+ stylistic choices that the formatter cannot decide for you. Each convention here is one judgment call applied consistently across the codebase.

## `var` vs explicit type

Use `var` when the right-hand-side reveals the type to the reader. Use the explicit type when the RHS hides it.

```csharp
// var — type is obvious from the RHS
var order = new Order(/* ... */);
var orders = new List<Order>();
var count = orders.Count;
var reference = "ORDER-12345";

// explicit — type is NOT obvious from the RHS
OrderResponse response = await sender.Send(query, ct);
IReadOnlyList<OrderSummary> summaries = await orderQueries.GetSummariesAsync(ct);
Result<Guid> result = await sender.Send(command, ct);
```

The test: pretend you cannot hover over the variable. Can you tell its type from the line itself? If yes, `var`. If no, name the type.

For built-in primitives, explicit type is preferred for documentation value:

```csharp
int pageSize = 20;            // explicit
DateTimeOffset now = clock.UtcNow;   // explicit
```

This contradicts the casual `var` convention some teams use; the .editorconfig setting `csharp_style_var_for_built_in_types = false:warning` enforces it.

## Primary constructors

Default to primary constructors for classes whose constructor only assigns collaborators:

```csharp
// Good — primary constructor
internal sealed class CreateOrderCommandHandler(
    AppDbContext db,
    TimeProvider timeProvider) : ICommandHandler<CreateOrderCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateOrderCommand command, CancellationToken ct)
    {
        // db and timeProvider are accessible directly
    }
}
```

Use a classic constructor when the body needs setup logic:

```csharp
// Good — classic constructor because setup is needed
public sealed class DatabaseHealthCheck : IHealthCheck
{
    private readonly DbConnection _connection;

    public DatabaseHealthCheck(IOptions<ConnectionOptions> options)
    {
        var connectionString = options.Value.ConnectionString;
        _connection = OpenConnection(connectionString);
        // ... more setup
    }
}
```

Do NOT mix primary and classic constructors in the same class.

## Collection expressions

C# 12+ collection expressions (`[]`) over `new List<T>()` / `new T[] { ... }`:

```csharp
// Good
string[] allowedMethods = ["GET", "POST", "PUT", "DELETE", "PATCH"];
List<Guid> ids = [];
var orders = new List<Order>();   // when you need a specific concrete type

// Bad
string[] allowedMethods = new string[] { "GET", "POST", "PUT", "DELETE", "PATCH" };
```

When the target type matters (`List<T>`, `HashSet<T>`, `Dictionary<TKey,TValue>`), keep the explicit constructor.

## Expression-bodied members

Use `=>` only when the body is ONE expression AND the result reads naturally:

```csharp
// Good — short, clear, one expression
public string FullName => $"{FirstName} {LastName}";
public override string ToString() => Name;

// Good — typed extension
public static OrderResponse ToResponse(this Order entity) =>
    new(entity.Id.Value, entity.CustomerId.Value, entity.Reference, entity.Notes);

// Bad — multi-line expression-bodied is harder to read than a block
public Result<Guid> Validate(string name) =>
    string.IsNullOrWhiteSpace(name)
        ? Result.Failure<Guid>(new Error("name.empty", "Name is empty.", ErrorType.Validation))
        : name.Length > 200
            ? Result.Failure<Guid>(new Error("name.too_long", "Name exceeds 200 chars.", ErrorType.Validation))
            : Guid.NewGuid();
```

When you find yourself nesting ternaries inside `=>`, switch to a method body with explicit `if` blocks.

## Pattern matching

Use pattern matching when it removes branches and reads naturally:

```csharp
// Good — clear, one expression per branch
return error.Type switch
{
    ErrorType.Validation => StatusCodes.Status400BadRequest,
    ErrorType.NotFound => StatusCodes.Status404NotFound,
    ErrorType.Conflict => StatusCodes.Status409Conflict,
    _ => StatusCodes.Status500InternalServerError
};

// Good — type-and-property pattern
if (exception is DbUpdateException { InnerException.Message: var msg } && msg.Contains("ORA-00001"))
{
    return Conflict();
}

// Bad — deeply nested switch expression with side effects
return command switch
{
    CreateOrderCommand c => HandleCreate(c) switch
    {
        { IsSuccess: true } => Ok(),
        var r => HandleError(r.Error)
    },
    // ...
};
```

When pattern matching nests, the reader loses track. Break into explicit blocks.

## File organization

Inside a class, members appear in this order. The reader who scans the file should find what they need at predictable positions.

1. Constants and static readonly fields.
2. Private instance fields (`_camelCase` with underscore).
3. Primary constructor (declared in the type line).
4. Public properties.
5. Public methods.
6. Internal methods.
7. Private methods.
8. Nested types (if any).

Within each group:
- Static members appear AFTER instance members of the same visibility.
- Members of related purpose group together with a single blank line between them.

```csharp
public sealed class SystemController(ISender sender) : ControllerBase
{
    // Constants
    private const int DefaultPageSize = 20;

    // Public properties (rare in controllers; usually none)

    // Public methods — actions in route-order is acceptable, alphabetical also acceptable;
    // pick ONE per class and apply consistently.
    [HttpPost]
    public async Task<IActionResult> Create(/* ... */) { /* ... */ }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<OrderResponse>> GetById(/* ... */) { /* ... */ }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(/* ... */) { /* ... */ }

    // Private helpers below
}
```

## Using directives

Outside the namespace, sorted alphabetically. System namespaces first, then others. `.editorconfig` enforces this.

```csharp
using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using MyApp.Modules.Sales.Application.Orders.CreateOrder;
using MyApp.SharedKernel;

namespace MyApp.Modules.Sales.Presentation.Orders;
```

Global usings live in `GlobalUsings.cs` at the project root and are reserved for genuinely universal types (e.g. `global using System.Threading.Tasks;`). They are NOT a way to hide imports.

## Braces

Open brace on a new line for type declarations, method declarations, and multi-line bodies. Same line for collection initializers and short property initializers.

```csharp
// Type declaration — brace on a new line
public sealed class Order
{
    // Method — brace on a new line
    public void UpdateReference(string newReference, DateTimeOffset now)
    {
        Reference = newReference;
        UpdatedAt = now;
    }

    // Auto-property — same line
    public string Reference { get; private set; } = string.Empty;

    // Collection initializer — same line
    private static readonly string[] Reserved = ["admin", "root", "system"];
}
```

Single-line `if` / `for` / `while` MAY omit braces when the body is ONE statement and the expression is short:

```csharp
// Acceptable
if (existing) return OrderErrors.ReferenceAlreadyTaken(command.Reference);

// Better — always brace if there is any doubt
if (existing)
    return OrderErrors.ReferenceAlreadyTaken(command.Reference);
```

NEVER omit braces around multi-line bodies, even with one statement:

```csharp
// Bad — looks fine until someone adds a second statement
if (existing)
    return OrderErrors.ReferenceAlreadyTaken(command.Reference);
    Log.Warning(/* never executes */);

// Good
if (existing)
{
    return OrderErrors.ReferenceAlreadyTaken(command.Reference);
}
```

## Discards

Use `_` for values you must accept but ignore:

```csharp
// Tuple deconstruction where one value is unused
var (status, _, _) = ParseResponse(raw);

// Out parameters that you must declare but do not need
if (int.TryParse(input, out _)) return true;
```

Never name an unused variable `temp` or `unused`. The `_` discard is the convention.

## Trailing commas

Use trailing commas in multi-line collection initializers, object initializers, and parameter lists:

```csharp
// Good — adding a member doesn't churn the previous line
var allowedMethods = new[]
{
    "GET",
    "POST",
    "PUT",
    "DELETE",   // trailing comma
};
```

The .editorconfig settings encourage this; reviewers reject diffs where the absence of a trailing comma is the sole reason for a previous-line change.

## Numeric literals

Use digit separators for numbers ≥ 1000:

```csharp
const int MaxPoolSize = 1_000;
const long MillisecondsPerYear = 31_536_000_000L;
```

`L` for long suffix, never lowercase `l` (looks like `1`). `F` / `D` for float / double when the literal precision matters.

## String formatting

Prefer interpolated strings (`$""`) for readability:

```csharp
var instance = $"{httpContext.Request.Method} {httpContext.Request.Path}";
```

Use `string.Concat` or `StringBuilder` only when profiling shows allocation pressure.

For multi-line strings, raw string literals (`""" """`):

```csharp
var sql = """
    SELECT id, name, created_at
    FROM systems
    WHERE team_id = :teamId
    """;
```

## Generic constraints

On the line(s) below the declaration, indented:

```csharp
public interface ICommandHandler<TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    Task<Result<TResponse>> Handle(TCommand command, CancellationToken ct);
}
```

NEVER on the same line as the type — readers cannot scan.
