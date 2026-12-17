# Naming

The single most important convention. A well-named symbol removes the need for comments and lets the reader skim safely.

## General rule

Read the name out loud. Does a sentence form that describes WHAT it is or WHAT it does?

- `CalculateOverdueInterest` — sentence forms.
- `Process`, `Handle`, `Manage`, `Do` — no sentence; rename.

## Classes

Nouns or noun phrases. The class is a THING.

| Good | Why |
|---|---|
| `Order`, `Customer`, `Product` | Domain noun, clear. |
| `CreateOrderCommand` | The thing this represents: a command to create an order. |
| `OrdersController` | An MVC controller for orders. |
| `DatabaseConnectionOptions` | Options for the database connection. |
| `DbUpdateExceptionHandler` | Handler for a specific exception type. |

| Bad | Why |
|---|---|
| `OrderManager` | "Manager" is a placeholder for a missing noun. What does it manage and how? |
| `OrderHelper` | "Helper" reveals nothing. Helper for what? |
| `OrderUtil`, `Utils`, `Helpers` | Same problem; vague drawer names. |
| `Service` (alone, suffix to everything) | Often means "I needed somewhere to put this". Acceptable for `XxxService` when X is a real service surface; suspect otherwise. |
| `Data`, `Info` | What data? What info? Rename. |

## Methods

Verb-first. The method does an ACTION.

| Good | Why |
|---|---|
| `GetOrderByIdAsync` | Verb + object + qualifier + async. |
| `Deactivate` | Verb. The receiver is implicit (`user.Deactivate(...)`). |
| `MapToProblem` | Verb describing the mapping target. |
| `IsValidName` | Predicate, boolean-shaped name. |
| `TryParseConnectionString` | The `Try` prefix signals "may fail without throwing". |

| Bad | Why |
|---|---|
| `Process(...)` | What does it process and how? |
| `Handle(...)` | Same. |
| `DoIt(...)`, `Execute(...)`, `Run(...)` | Verb without object; meaningless alone. |
| `OrderHandling(...)` | Noun where a verb belongs. |
| `Manage(...)` | Manage what? The verb hides the operation. |

### Method name reveals the return shape

A reader should predict the return type from the name:

- `GetX` → returns `X` or throws / returns null.
- `TryGetX` → returns `(bool, X)` pattern or `X?`.
- `FindX` → returns `X?`.
- `IsX`, `HasX`, `CanX` → returns `bool`.
- `ToX` → returns `X` (conversion).
- `AsX` → returns the SAME instance viewed as `X` (view, not copy).
- `EnsureX` → returns `X`, creates if missing.
- `CreateX` → returns a new `X`.

## Variables and parameters

Camel-case nouns describing the role in the local scope. Single-letter only for lambda parameters with one obvious meaning (`s => s.Name`).

| Good | Why |
|---|---|
| `system`, `team`, `request` | Clear role. |
| `currentUser` | Distinguishes from any other `User` in scope. |
| `pageSize`, `pageIndex` | Reveal intent unambiguously. |
| `ct` | Established convention for `CancellationToken`. |

| Bad | Why |
|---|---|
| `obj`, `temp`, `tmp`, `data`, `item` | Reveal nothing. |
| `s1`, `s2`, `result1` | Numbers hide intent. If two of the same kind exist, name them by ROLE. |
| `theOrder`, `myOrder` | "The"/"my" are noise. |

### Avoid Hungarian notation revivals

- ❌ `strName`, `intCount`, `bIsActive` — the type system knows the type.
- ❌ `_pvtField`, `mField`, `g_global` — modern C# uses `_field` for private fields and nothing else.

## Booleans

Always prefix one of: `Is`, `Has`, `Can`, `Should`, `Was`. The name should read as a true/false question.

| Good | Bad |
|---|---|
| `IsActive` | `Active` |
| `HasPendingChanges` | `PendingChanges` (boolean) |
| `CanDelete` | `Deletable` (ambiguous) |
| `ShouldRetry` | `Retry` (boolean — is it a verb or a flag?) |
| `WasModified` | `Modified` (boolean) |

`Flag` is forbidden as a name — it leaks implementation.

## Async methods

The `Async` suffix is mandatory:

```csharp
// Good
public Task<Result<OrderResponse>> GetByIdAsync(OrderId id, CancellationToken ct);

// Bad — looks synchronous to a hurried reader
public Task<Result<OrderResponse>> GetById(OrderId id, CancellationToken ct);
```

The suffix is for the SHAPE of the call site, not the implementation. Even if the body has no `await`, if the return is `Task<T>`, the suffix is there.

## Files and namespaces

Filename = the single public type in the file. Namespace = folder path. Both must agree.

```
File:      src/Modules/Sales/.../Application/Orders/CreateOrder/CreateOrderCommand.cs
Type:      CreateOrderCommand
Namespace: MyApp.Modules.Sales.Application.Orders.CreateOrder
```

Multiple internal helpers can live in the same file as the public type IF they are tiny and used only by it. Otherwise, one file per type.

## Test names

Two acceptable styles. Pick ONE per project area and be consistent.

### Style A — Should-When (preferred for behavior tests)

```csharp
public sealed class OrderTests
{
    [Fact]
    public void Should_RaiseReferenceAlreadyTaken_When_ReferenceDuplicatedInScope() { /* ... */ }

    [Fact]
    public void Should_TrimWhitespace_When_ReferenceProvidedWithLeadingSpaces() { /* ... */ }
}
```

The name reads as a sentence describing the test's promise.

### Style B — UnderTest_Scenario_Expected (good for unit-level)

```csharp
public sealed class OrderTests
{
    [Fact]
    public void Create_WhenReferenceIsEmpty_ReturnsValidationError() { /* ... */ }

    [Fact]
    public void Cancel_WhenReasonIsEmpty_ReturnsValidationError() { /* ... */ }
}
```

Either is fine. Mixing both styles inside the same test class is NOT fine.

### Forbidden test names

- `Test1`, `TestCase`, `MyTest`.
- `Works`, `WorksCorrectly`, `OK`.
- Names that require reading the test body to understand the scenario.

## Acronyms

- Two-letter acronyms: ALL CAPS — `IOOptions`, `IPAddress`.
- Three or more letters: only the FIRST letter uppercase — `XmlReader`, `HtmlParser`, `JsonDocument`.
- Exception: `ID` — write `Id` always (`OrderId`, not `OrderID`).

## Generic parameters

- `T` for a single type parameter when its role is obvious from context.
- `TKey`, `TValue` for paired type parameters.
- `TEntity`, `TResponse`, `TCommand` when the role of the type clarifies usage.

```csharp
// Single, obvious
public interface IRepository<T> { /* ... */ }

// Paired
public interface IDictionary<TKey, TValue> { /* ... */ }

// Role-revealing
public interface ICommandHandler<TCommand, TResponse>
    where TCommand : ICommand<TResponse> { /* ... */ }
```

## When a great name still needs a comment

If you have an excellent name and you are still tempted to write a comment, the comment is probably about WHY, not WHAT. That is correct. See [size-and-comments](size-and-comments.md).
