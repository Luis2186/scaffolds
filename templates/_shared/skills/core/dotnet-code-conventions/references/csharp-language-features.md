# C# Language Features

Modern C# constructs that change how you write and read code — with their non-obvious traps. Cover these in code review before merging.

## C# 14 — extension members

The `extension` keyword replaces the `static class + this` pattern and adds support for **extension properties** and **static extension members**, which the old pattern could not express.

```csharp
// Old: extension method only, no properties
public static class OrderExtensions
{
    public static bool IsOverdue(this Order order) => order.DueAt < DateTimeOffset.UtcNow;
}

// C# 14: extension block — can add properties and static members
public static class OrderExtensions
{
    extension(Order order)
    {
        public bool IsOverdue => order.DueAt < DateTimeOffset.UtcNow;

        public string DisplayStatus =>
            order.IsOverdue ? "Overdue" : order.Status.ToString();

        public void MarkCompleted(DateTimeOffset now) => order.CompletedAt = now;
    }

    extension(Order)
    {
        // Static extension — called as Order.CreateDraft(...)
        public static Order CreateDraft(Guid customerId) =>
            new(Guid.NewGuid(), customerId, OrderStatus.Draft);
    }
}
```

**Member-organization rule**: extension properties that compute a derived value belong in an `extension` block in the same file as the nearest related static class. Extension methods that add behaviour on an external type go in a dedicated `{Type}Extensions.cs` file.

Both syntaxes compile to the same IL. Old `this`-parameter extensions remain valid — there is no need to migrate existing code.

## C# 13 — `System.Threading.Lock`

`System.Threading.Lock` (introduced in .NET 9 / C# 13) replaces `private readonly object _gate = new()` for lock objects. It uses a more efficient synchronization API internally.

> **Target framework requirement**: `System.Threading.Lock` is a BCL type that ships in the .NET 9 runtime. A project targeting `net8.0` with `LangVersion 13` cannot use it — the type does not exist in the .NET 8 BCL. Upgrade the target framework to `net9.0` (or later) before adopting this type.

```csharp
// Old — works, but uses System.Threading.Monitor under the hood
private readonly object _gate = new();
public void DoWork()
{
    lock (_gate) { /* ... */ }
}

// C# 13+ — preferred
private readonly System.Threading.Lock _gate = new();
public void DoWork()
{
    lock (_gate) { /* ... */ }
}
```

The `lock` statement on a `Lock` instance automatically uses `Lock.EnterScope()` and the `ref struct` Dispose pattern — faster and allocation-free compared to `Monitor`.

**Hard rule**: new code uses `System.Threading.Lock`. Do not use `lock (this)` or `lock (typeof(X))` — external callers can deadlock you.

## New LINQ methods (.NET 6 – .NET 9)

Prefer these over their verbose equivalents. Less code, same readability.

| Method | .NET | Replaces | When to use |
|---|---|---|---|
| `MinBy(selector)` | 6 | `OrderBy(...).First()` | Get the element with the minimum projected value. |
| `MaxBy(selector)` | 6 | `OrderByDescending(...).First()` | Get the element with the maximum projected value. |
| `Chunk(size)` | 6 | `Skip`/`Take` loop | Split a sequence into fixed-size batches (e.g., bulk inserts). |
| `DistinctBy(selector)` | 6 | `GroupBy(...).Select(g => g.First())` | Deduplicate by a projected key while keeping the first occurrence. |
| `Take(Range)` | 6 | `Skip(n).Take(m)` | Slice with C# range syntax: `Take(2..5)`. |
| `CountBy(keySelector)` | 9 | `GroupBy(...).ToDictionary(g => g.Key, g => g.Count())` | Count occurrences per key in one step. |
| `AggregateBy(key, seed, func)` | 9 | `GroupBy(...).ToDictionary(g => g.Key, g => g.Aggregate(...))` | Aggregate per key in one step (sum, max, custom). |
| `Index()` | 9 | External counter in `foreach` | Iterate with `(index, item)` tuples. |

```csharp
// CountBy — count orders per status
var countByStatus = orders.CountBy(o => o.Status);

// AggregateBy — sum quantity per category
var totalQty = items.AggregateBy(
    keySelector: i => i.Category,
    seed: 0,
    func: (acc, i) => acc + i.Quantity);

// Index — enumerate with position
foreach (var (i, item) in items.Index())
    Console.WriteLine($"{i}: {item.Name}");
```

**When NOT to use**: `CountBy` and `AggregateBy` materialise results in memory. For large sets that can be pushed to the DB, prefer EF Core `GroupBy` with server-side translation.

## Collection expressions `[...]` (C# 12)

Collection expressions replace all previous collection-initialization syntaxes with a uniform `[...]` form. The compiler generates the most efficient representation for the target type.

```csharp
// Prefer: uniform, allocation-aware
string[] methods = ["GET", "POST", "PUT", "DELETE"];
List<Guid> ids = [];                  // compiles to Array.Empty / Enumerable.Empty equivalent
IReadOnlyList<string> tags = [];

// Spread element — merge collections without concat or AddRange
int[] first = [1, 2, 3];
int[] second = [4, 5, 6];
int[] all = [..first, 0, ..second];   // [1, 2, 3, 0, 4, 5, 6]
```

**When to keep the explicit constructor**: `new Dictionary<K,V>()`, `new HashSet<T>()`, or any type that requires constructor arguments (capacity, comparer). The `[]` syntax targets the element type, not the container constructor.

## Primary constructor caveats (C# 12)

Primary constructors are correct for classes that only assign collaborators. Three non-obvious traps:

### Trap 1: parameters are mutable

A captured primary constructor parameter is NOT `readonly`. Any method in the class can reassign it.

```csharp
// Dangerous: priceCalculator can be reassigned inside any method
public class InvoiceService(IPriceCalculator priceCalculator)
{
    public void BreakThings()
    {
        priceCalculator = null!; // compiles — no warning
    }
}

// Safer: assign to a readonly field when you need the guarantee
public class InvoiceService(IPriceCalculator priceCalculator)
{
    private readonly IPriceCalculator _priceCalculator = priceCalculator;
}
```

For DI collaborators that should never change, assigning to a `readonly` field is safer. For classes whose only job is to route calls to injected services, the primary constructor form is fine and concise.

### Trap 2: double-copy in inheritance

When a derived class captures a base-class primary constructor parameter in its own methods, the compiler creates a **second copy** of that parameter in the derived class. The base class and derived class then hold independent copies that can diverge.

```csharp
// Trap: two separate `name` values exist at runtime
public class Base(string name)
{
    public string Name { get; } = name;   // stored in Base
}

public class Derived(string name, int rank) : Base(name)
{
    // `name` here is Derived's copy — independent of Base.Name
    public override string ToString() => $"{name}, rank {rank}";   // wrong: use Name instead
}

// Correct: use the property, not the parameter
public class Derived(string name, int rank) : Base(name)
{
    public override string ToString() => $"{Name}, rank {rank}";
}
```

**Rule**: in a derived class, never capture a base-class constructor parameter directly in methods. Always reference the exposed property from the base class.

### Trap 3: mixing primary and classic constructors

One form per class. Mixing produces ambiguity about what is stored and what is transient.

## Pattern-matching precedence trap

`not` binds to the **immediately following pattern**, not to the whole expression. This is a **correctness bug** — the code compiles without warning but produces the wrong result.

```csharp
// WRONG: parses as (not A) or B — matches when status is not Pending, OR when status is Delivered
return status is not OrderStatus.Pending or OrderStatus.Delivered;

// CORRECT: add parentheses to negate the compound pattern
return status is not (OrderStatus.Pending or OrderStatus.Delivered);
```

Mnemonic: `not` is a prefix operator — it binds tight. Always parenthesise when combining `not` with `or`/`and`.

## `init`-only and `required` members (C# 9 / C# 11)

`init` makes a property settable only in object initialisers. `required` forces callers to assign a property in the initialiser, or the code does not compile.

```csharp
public sealed class ConnectionOptions
{
    public required string Host { get; init; }
    public required int Port { get; init; }
    public string? Database { get; init; }   // optional
}

// Good — compiler enforces both required properties
var opts = new ConnectionOptions { Host = "localhost", Port = 5432 };

// Bad — missing Port → compile error
var opts = new ConnectionOptions { Host = "localhost" };
```

**Caveat**: `required` is a compile-time check only. If an object is created via reflection (e.g., deserialisation, some DI containers), the check is bypassed at runtime and the property is left at its default value. `System.Text.Json` in .NET 8+ is an exception — it honours `required` during deserialisation.

**Caveat 2: constructor bypass**. If a class has both `required` properties AND a constructor, calling the constructor alone does NOT satisfy `required`. The caller must still provide an object initialiser.

```csharp
public class User
{
    public User(string name) => Name = name;
    public required string Name { get; init; }
}

// Fails to compile — required is not satisfied by the constructor call alone
var u = new User("Alice");

// Must use both
var u = new User("Alice") { Name = "Alice" };
```

**Solution: `[SetsRequiredMembers]`** (from `System.Diagnostics.CodeAnalysis`). Apply this attribute to a constructor to tell the compiler that the constructor itself satisfies all `required` members. Callers no longer need an object initialiser.

```csharp
using System.Diagnostics.CodeAnalysis;

public class User
{
    [SetsRequiredMembers]
    public User(string name) => Name = name;

    public required string Name { get; init; }
}

// Compiles — constructor is marked as satisfying required members
var u = new User("Alice");
```

`[SetsRequiredMembers]` is the idiomatic way to bridge `required` properties with a traditional constructor. Use it when you want both constructor-based initialization and the `required` contract for callers who use object initialisers directly (e.g., in tests or factory methods).

Prefer `required` on `record` types or option classes where all initialization happens via object initialisers. On classes with significant constructors, use the constructor exclusively (with `[SetsRequiredMembers]` if `required` properties are also present) and skip `required` on properties that the constructor always sets.

## Exception rethrow semantics

There are three ways to propagate an exception. Only one of them is correct in most situations.

```csharp
catch (SomeException ex)
{
    // CORRECT — preserves original stack trace
    throw;

    // FORBIDDEN — resets the stack trace to this line; original call site is lost
    throw ex;

    // CORRECT — wrap with context; pass the original as inner exception
    throw new ApplicationException("Context message here.", ex);
}
```

**Hard rule**: `throw ex;` is forbidden. It destroys diagnostic information. If you need to add context, wrap: `throw new OperationException("What was happening", ex)`. If you just want to propagate, use bare `throw;`.

The `IExceptionHandler` middleware handles unhandled exceptions centrally. Local `catch` blocks exist only for **specific, recoverable** exceptions — not for logging and rethrowing.
