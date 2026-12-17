# Anti-Patterns

Consolidated catalogue of code-style mistakes the codebase MUST refuse. Each entry pairs the mistake with the cost.

## Naming

### ❌ Names that need a comment to be understood
The rename absorbs the comment. The code reads cleanly without the prose tax.

### ❌ `Process`, `Handle`, `Manage`, `Do`, `Execute` as method names
Verb without object. Vague enough to mean anything. Renames itself trivially: name what is processed AND what is produced (`MapRequestToCommand`, `ApplyRetryPolicy`).

### ❌ `Manager`, `Helper`, `Util`, `Utils`, `Common` as class names
Drawer names. Hide a missing concept. Rename after the concept or split the methods into specific classes.

### ❌ Hungarian notation (`strName`, `intCount`, `bIsActive`)
The type system knows the type. Variable names describe ROLE, not TYPE.

### ❌ Single-letter names outside lambda parameters
`s1`, `tmp`, `obj` reveal nothing. The exception: a lambda whose single parameter is unambiguous in scope (`s => s.Name`).

### ❌ Booleans without an `Is`/`Has`/`Can`/`Should`/`Was` prefix
`Active`, `Flag`, `Status` (boolean) leave the reader guessing whether they are predicates or values.

### ❌ Test names like `Test1`, `Works`, `OK`
The name should describe the scenario AND the expected behavior. If you have to read the test body to understand the scenario, the name failed.

### ❌ Generic acronyms in PascalCase wrong (`SystemID`, `XMLParser`)
Two-letter: ALL CAPS (`IO`, `IP`). Three+ letters: PascalCase (`Xml`, `Html`). `ID` is the only exception: always `Id`.

## Size and shape

### ❌ Methods over 40 lines that do not extract
At the hard cap, ONE of two things is true: there are two responsibilities (extract), or the algorithm is one long straight line (leave it). Sweeping every long method into helpers is busywork.

### ❌ "Refactoring" that adds helpers to satisfy a line-count rule
The reader's clarity is the goal, not the line count. A 30-line clear method beats two 15-line opaque methods.

### ❌ Methods with 5+ parameters
Group related parameters into a `record`. Methods with long parameter lists are calling out for a missing abstraction.

### ❌ `#region` / `#endregion` to hide code
Hiding code does not reduce its complexity; it only delays the reader's encounter with it. If the class has regions, the class is too big — split.

### ❌ Two blank lines in a row
Signals two distinct sections within one method. Split into two methods (or one method that takes a different shape).

### ❌ Multiple public types in one file
Each public type lives in its own file. Internal helpers used only by the public type may share.

## Comments

### ❌ Comments that restate the code
```csharp
// Get the order by id
public Task<Order> GetByIdAsync(OrderId id, CancellationToken ct);
```
Tax without value. Delete.

### ❌ Comments that describe the WHAT
Code with good names already says what it does. Comments describe WHY (a non-obvious choice, a hidden constraint, a workaround).

### ❌ TODOs without a tracker reference
`// TODO: improve` rots. `// TODO(NEXUS-123): handle locale case` is actionable.

### ❌ Commented-out code
Git remembers. Delete.

### ❌ Comments referencing the current PR / task
`// Fixes ticket NEXUS-42 — Q3 2026 deployment` ages instantly. The PR description is the right home.

### ❌ Banner comments dividing sections
```csharp
//==================================================
//                  PRIVATE METHODS
//==================================================
```
The reader can see they are private from the visibility modifier. Banner comments are visual noise.

### ❌ Out-of-date XML doc
Worse than no doc — actively misleads. Either keep it accurate or delete it.

## Style

### ❌ `var` when the RHS hides the type
`var result = await sender.Send(command, ct);` — what type is `result`? The reader cannot tell. Use `Result<Guid> result = ...`.

### ❌ Mixing primary and classic constructors in the same class
Pick one. Mixing reveals indecision.

### ❌ Expression-bodied multi-line ternaries
```csharp
public Result<X> Foo() =>
    cond1 ? a : cond2 ? b : cond3 ? c : d;
```
At three levels of `?`, switch to a block with explicit `if`.

### ❌ Deeply nested pattern matching with side effects
Pattern matching shines for transformation. Side effects inside branches obscure intent. Hoist the side effect out.

### ❌ Missing trailing commas in multi-line initializers
Adding a new entry touches the previous line. The diff is noisier than it needs to be.

### ❌ `new List<T>()` for collection initialization in 2026
C# 12+ has `[]`. Use it.

### ❌ Forgetting the `Async` suffix
The call site cannot tell whether to `await`. The convention exists for the READER, not the writer.

### ❌ `using` directives inside the namespace
ASP.NET Core conventions place using outside the namespace block. `.editorconfig` enforces it.

## Async

### ❌ `.Result`, `.Wait()`, `.GetAwaiter().GetResult()`
Deadlock in worst cases, starve the thread pool always. Always `await` a Task.

### ❌ `async void` outside framework event handlers
Exceptions terminate the process silently. Use `async Task` always.

### ❌ `Task.Run` wrapping async I/O
Wastes a thread. `await` directly.

### ❌ Forgetting to forward `CancellationToken`
The query runs to completion after the client aborts. Wasted DB work. `CA2016` is enforced as an error.

### ❌ Sync API exposed when an async one exists
`.ToList()` on an EF query when `.ToListAsync(ct)` is available. Sync blocks the thread.

## Null handling

### ❌ `null!` without a justifying comment
Silent suppression of the compiler's null analysis. If the property is truly never null at runtime, document why. If you cannot document why, refactor.

### ❌ `== null` instead of `is null`
`==` can be overloaded; `is` cannot. Subtle bugs follow from `==` on records.

### ❌ Nullable collections by default
A null `List<T>` means "data not loaded". Most of the time you want the empty collection. Default to `[]`.

### ❌ `string?` returns from methods that "find" things
Prefer `XxxOrDefault` patterns with explicit nullability. Mixing "may be empty" and "may be missing" semantics inside one return type confuses callers.

### ❌ Pervasive null checks for parameters of internal methods
The compiler enforces non-null at the type level. Adding `if (x is null) throw ...` inside internal methods that take `string` (not `string?`) is redundant noise. Validate at the external boundary (controllers, public API).

## Error handling

### ❌ Try/catch in controllers
`IExceptionHandler` translates exceptions globally. Local try/catch breaks the consistency.

### ❌ Catching `Exception` to log then rethrow
Duplicates the central log entry. Either handle (recover, translate) or do not catch.

### ❌ Swallowing exceptions
`try {} catch {}` hides bugs. If the exception is truly safe to ignore, name the type AND comment why.

### ❌ Using exceptions for expected validation failures
`throw new ValidationException("Name is required.")` from a handler. Validation failures are EXPECTED — return `Result.Failure(...)`.

### ❌ Returning `null` to signal "failed"
The caller cannot distinguish "not found" from "error". Use `Result<T>` with an `Error.Type` to carry the distinction.

## Logging

### ❌ Concatenated log messages: `LogInfo($"Order {id}")`
Loses structured field. Searches that should be free become string searches. Always use templates: `LogInformation("Order {OrderId}", id)`.

### ❌ Logging the full request body
PII, tokens, secrets. Filter to safe explicit fields.

### ❌ Logging secrets, tokens, connection strings
Anywhere. Including dev. Habits formed in dev leak to prod.

### ❌ Log levels misused
`Information` for "DB query took 4.2ms" is noise. `Error` for an expected 404 is misleading. Choose levels that align with operator response: Critical = page someone, Error = needs investigation, Warning = trend to watch, Information = routine.

### ❌ Logging before AND after every async call
Adds 2x the noise. Log the OUTCOME at the boundary, not every step. Tracing handles the rest.

## Threading and shared state

### ❌ Locking on `this` or on a type
External code can lock on the same object and deadlock. Use a private `_gate` object.

### ❌ Sharing a `DbContext` across threads
`DbContext` is per-request scoped and NOT thread-safe. Background work creates its own scope via `IServiceScopeFactory`.

### ❌ Mutable static state
Globals masquerading as services. If a static needs synchronization, it should be an injected service with a clear lifetime instead.

## Cultural / cargo-cult

### ❌ "We always use AutoMapper"
The Hard Rules ban it. Cargo-culting community defaults is not a justification for overriding project conventions.

### ❌ Three-letter prefixes (`SvcOrder`, `RepoCustomer`, `DalUser`)
Hungarian-notation revival. csproj boundaries already tell you which layer.

### ❌ "Util" / "Helper" namespace
Drawer of last resort. Names should describe the concept the contents share.

### ❌ Patterns from blog posts applied without the use case
Hexagonal, Event Sourcing, CQRS-with-separate-DB are good FOR their use cases. Cite the use case when proposing them.

### ❌ "Following the pattern" without naming the cost the pattern avoids
The principle is dead weight without the cost. "We use Mediator because we need pipeline behaviors for validation and audit" is a justification. "We use Mediator because it is the pattern" is cargo cult.
