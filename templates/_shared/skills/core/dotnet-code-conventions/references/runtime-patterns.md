# Runtime Patterns

Async, null-safety, error handling, and logging — the conventions that govern how the code BEHAVES at runtime. These are not style preferences; getting them wrong introduces real bugs.

## Async / await

### `Async` suffix on the method name

Every method returning `Task` or `Task<T>` carries the `Async` suffix:

```csharp
// Good
public Task<Result<OrderResponse>> GetByIdAsync(OrderId id, CancellationToken ct);
public Task SaveChangesAsync(CancellationToken ct);

// Bad — looks synchronous from the call site
public Task<Result<OrderResponse>> GetById(OrderId id, CancellationToken ct);
```

The suffix is for the CALL SITE — even if the method body has no `await` because it just forwards a Task.

### CancellationToken is the LAST parameter

```csharp
// Good
public async Task<Result<Guid>> Handle(CreateOrderCommand command, CancellationToken ct) { /* ... */ }

// Bad — ct in the middle hides it from the caller
public async Task<Result<Guid>> Handle(CancellationToken ct, CreateOrderCommand command) { /* ... */ }
```

The parameter is conventionally named `ct` (short and ubiquitous) or `cancellationToken` (verbose but clear). Pick ONE per project — recommended default is `ct`.

### Forward CancellationToken to every internal `await`

```csharp
// Good
public async Task<Result<OrderResponse>> Handle(GetOrderQuery query, CancellationToken ct)
{
    var entity = await db.Orders
        .AsNoTracking()
        .FirstOrDefaultAsync(o => o.Id == OrderId.From(query.Id), ct);   // ct forwarded

    return entity is null
        ? OrderErrors.NotFound(query.Id)
        : entity.ToResponse();
}

// Bad — ct accepted but ignored
public async Task<Result<OrderResponse>> Handle(GetOrderQuery query, CancellationToken ct)
{
    var entity = await db.Orders
        .AsNoTracking()
        .FirstOrDefaultAsync(o => o.Id == OrderId.From(query.Id));   // ct dropped
    // ...
}
```

`CA2016` is enforced as an error in `.editorconfig` — the build fails if a CancellationToken is not forwarded.

### NEVER block on a Task

```csharp
// Forbidden — all three deadlock or starve the thread pool
var result = task.Result;
task.Wait();
var value = task.GetAwaiter().GetResult();

// Correct
var result = await task;
```

Even in synchronous-only contexts (rare), prefer `async Main` or restructure. The blocking forms are bugs waiting to happen.

### NEVER `async void`

```csharp
// Forbidden — exceptions terminate the process
private async void OnButtonClick(object sender, EventArgs e) { /* ... */ }

// Correct
private async Task OnButtonClickAsync(object sender, EventArgs e) { /* ... */ }
```

The only legitimate `async void` is an event handler with an external framework signature requirement. A REST/CQRS app has none.

### `ConfigureAwait(false)` is NOT used

ASP.NET Core has no SynchronizationContext. `ConfigureAwait(false)` adds noise without benefit. `CA2007` is suppressed in `.editorconfig`.

### When to use `ValueTask`

Almost never. `Task` is the default. Use `ValueTask` only when:

- Profiling shows allocation pressure from the Task.
- The method is hot AND often completes synchronously.

`ValueTask` has subtle rules (one `await`, no caching, no `WhenAll`) that catch developers off guard. Default to `Task` everywhere.

## Null handling

### Nullable reference types are ON solution-wide

The build fails if you treat a `string?` as `string` without a null check. This is the foundational rule — every other null guideline depends on it.

```csharp
// Good — explicit null check
if (request.Description is not null)
    UpdateDescription(request.Description);

// Good — null-conditional
var trimmed = request.Description?.Trim();

// Bad — silently coerced; compiler warns
var trimmed = request.Description.Trim();
```

### `is null` over `== null`

```csharp
// Good
if (entity is null) return OrderErrors.NotFound(id);
if (entity is not null) entity.Update(/* ... */);

// Bad
if (entity == null) return OrderErrors.NotFound(id);
if (entity != null) entity.Update(/* ... */);
```

`is null` is pattern-matching, not equality. It cannot be overloaded by an operator. `==` can — and a sneaky `==` operator on a record can produce confusing results.

### `null!` is forbidden without a comment

```csharp
// Forbidden — silent null suppression
public string Name { get; private set; } = null!;

// Acceptable — comment justifies why the null is impossible at runtime
public string Name { get; private set; } = null!;   // Initialized by EF via reflection in OnModelCreating
```

The comment must explain why the property is never observed as null in practice. Patterns where `null!` is justified:

- EF-mapped entity properties set via reflection.
- Properties initialized by a framework callback before first access.

Outside these cases, refactor to a constructor parameter or a nullable type.

### Required members (C# 11+) over `null!`

```csharp
// Better — compiler forces initialization
public sealed class ConnectionOptions
{
    public required string ConnectionString { get; init; }
}
```

`required` lets the compiler enforce non-null without runtime cost. Use it for options classes and records.

### Default for collections is empty, not null

```csharp
// Good
public IReadOnlyList<string> Tags { get; private set; } = [];

// Bad — null collections force every caller to null-check
public IReadOnlyList<string>? Tags { get; private set; }
```

A null collection means "the data was not loaded". An empty collection means "the data was loaded and there are no items". Most of the time you want the latter.

## Error handling

### Result pattern for expected failures

```csharp
// Good — Result carries the failure case
public async Task<Result<Guid>> Handle(CreateOrderCommand command, CancellationToken ct)
{
    var existing = await db.Orders
        .AsNoTracking()
        .AnyAsync(o => o.CustomerId == command.CustomerId && o.Reference == command.Reference, ct);

    if (existing)
        return OrderErrors.ReferenceAlreadyTaken(command.Reference);   // returns Result.Failure

    // ... happy path returns Guid (implicit conversion to Result<Guid>.Success)
}
```

The caller pattern-matches on the result. No try/catch needed for "reference already taken" — it is not exceptional, it is expected.

### Exceptions for programmer errors only

```csharp
// Good — invariant violation. The CALLER promised this would not happen.
public void Rename(string newName, DateTimeOffset now)
{
    ArgumentException.ThrowIfNullOrWhiteSpace(newName);
    if (newName.Length > 200)
        throw new ArgumentOutOfRangeException(nameof(newName), "Name exceeds 200 characters.");

    Name = newName;
    UpdatedAt = now;
}

// Bad — using exceptions for expected validation
public void Rename(string newName, DateTimeOffset now)
{
    if (string.IsNullOrWhiteSpace(newName))
        throw new ValidationException("Name is required.");   // expected failure, not exceptional
    // ...
}
```

The test: if a properly-behaving caller could trigger this failure, it is a Result. If only a buggy caller could trigger it, it is an exception.

### Helpers for precondition checks

C# 11+ provides static helpers that throw `ArgumentException` / `ArgumentOutOfRangeException` with consistent messages:

```csharp
ArgumentException.ThrowIfNullOrWhiteSpace(name);
ArgumentNullException.ThrowIfNull(handler);
ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pageSize);
ArgumentOutOfRangeException.ThrowIfGreaterThan(pageSize, 100);
```

These produce better error messages than manual `if (x is null) throw new ...` blocks.

### NEVER catch `Exception` to log and rethrow

```csharp
// Forbidden
try
{
    await DoSomethingAsync(ct);
}
catch (Exception ex)
{
    logger.LogError(ex, "Something failed.");
    throw;
}
```

`IExceptionHandler` logs centrally. Local catches duplicate the log entry and pollute traces. The only legitimate catch is one that handles a SPECIFIC exception type AND takes a SPECIFIC recovery action (translate to Result, retry, fall back to a default).

### NEVER swallow exceptions

```csharp
// Forbidden
try { /* ... */ } catch { }
try { /* ... */ } catch (Exception) { }
```

If you must ignore an exception, name the specific type AND comment why:

```csharp
try
{
    File.Delete(tempPath);
}
catch (IOException)
{
    // The temp file is best-effort cleanup; leaving it around is acceptable.
}
```

## Logging

### Structured logging with explicit fields

```csharp
// Good — fields are queryable, no string concatenation
logger.LogInformation(
    "Order {OrderId} created for customer {CustomerId} by {Actor}.",
    orderId, customerId, currentUser.Email);

// Bad — string concatenation, unsearchable
logger.LogInformation($"Order {orderId} created for customer {customerId}.");

// Bad — body logged as opaque payload
logger.LogInformation("Request received: {Body}", JsonSerializer.Serialize(request));
```

Field names in `{PascalCase}`. Order matches the message order.

### Log levels

| Level | When |
|---|---|
| `Trace` | Diagnostic detail rarely useful; verbose internal state. Off in production. |
| `Debug` | Diagnostic info useful when debugging. Off in production by default. |
| `Information` | Normal operations worth recording: requests, command completions, dispatches. |
| `Warning` | Recoverable abnormal situations: retry succeeded after one failure, deprecated API used. |
| `Error` | A request or operation failed and must be examined. Errors that user actions may have caused. |
| `Critical` | System cannot continue: database unreachable for >30s, configuration invalid. |

### NEVER log secrets, tokens, PII

```csharp
// Forbidden
logger.LogInformation("User authenticated with token {Token}", token);
logger.LogInformation("Connection string: {Cs}", connectionString);

// Acceptable — log a non-sensitive identifier
logger.LogInformation("User {UserId} authenticated", userId);
```

If the company has PII rules (likely), document them and enforce via review. Serilog destructuring with `[NotLogged]` attributes is a stronger guard if available.

### Use `LoggerMessage` source-generation for hot paths

For high-frequency log calls (e.g. inside the Mediator pipeline), the source-generated form is allocation-free:

```csharp
internal static partial class OrderLog
{
    [LoggerMessage(Level = LogLevel.Information,
        Message = "Order {OrderId} created for customer {CustomerId}")]
    public static partial void OrderCreated(ILogger logger, Guid orderId, Guid customerId);
}

// Call site
OrderLog.OrderCreated(logger, order.Id.Value, order.CustomerId.Value);
```

Use only when profiling shows logging is a hot path. For normal application code, the runtime form is fine.

## Concurrency and threading

### NEVER `lock` on a public object

```csharp
// Forbidden — external code can lock on `this` and deadlock
public void DoSomething()
{
    lock (this) { /* ... */ }
}

// Correct — private lock object
private readonly object _gate = new();
public void DoSomething()
{
    lock (_gate) { /* ... */ }
}
```

Better: avoid `lock` entirely. CQRS handlers are scoped per request; shared mutable state is rare. If you need it, use `SemaphoreSlim` for async-friendly locking.

### NEVER share a `DbContext` across threads

`DbContext` is scoped per request and is NOT thread-safe. Background work that needs DB access creates its own scope via `IServiceScopeFactory`.

### `Task.Run` is for CPU-bound work only

```csharp
// Bad — wrapping async I/O in Task.Run
var result = await Task.Run(() => db.Systems.FirstOrDefaultAsync(ct));

// Good — just await; no extra thread
var result = await db.Systems.FirstOrDefaultAsync(ct);
```

`Task.Run` exists for true CPU work that would block the current thread (cryptography, parsing, calculation). Wrapping I/O in it wastes a thread.
