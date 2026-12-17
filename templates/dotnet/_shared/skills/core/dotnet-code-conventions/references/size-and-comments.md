# Size and Comments

Two related disciplines: how big a unit of code is allowed to grow, and when written prose actually helps the reader vs adds noise.

## Targets vs hard caps

| Unit | Target | Hard cap | What to do at the cap |
|---|---|---|---|
| Method body | 20 lines | 40 lines | Find a sub-operation with its own name; extract. If the body is a single straight-line algorithm, leave it. |
| Class | 200 lines | 400 lines | Split by reason-to-change, NOT by file size. See [naming](naming.md). |
| File | One public type | One public type | Internal helpers used only here are OK in the same file. |
| Constructor parameters | 4 | 4 | Group related parameters into a `record` (`CreateOrderRequest`, `PagedQueryParams`, `ConnectionOptions`). |
| Lines per logical block (between blank lines) | 6 | 10 | Split mentally with a blank line and a comment header if needed. |

## The clarity override

The targets exist because LARGE code tends to be UNCLEAR code. But large can be clear and short can be obscure. When the choice is:

- A 30-line straight-line method that the reader can follow once, OR
- Two 15-line methods that force the reader to jump between them,

prefer the 30-line method. **Compression that loses readability is rejected.**

This is the most important rule on this page. Size targets are heuristics; reader clarity is the actual goal.

## When to extract a method

YES extract when:
- A block of 5+ lines has a name that you can articulate (`ValidateInput`, `BuildAddressLine`, `ConvertToOracleRaw16`).
- The same block appears (or will appear) in multiple methods AND encodes the same KNOWLEDGE.
- A block is conceptually distinct from the surrounding lines (e.g. "this block validates the input; the rest performs the operation").

NO extract when:
- The extracted method would have a vague name (`Helper1`, `Process`, `Step2`).
- The extracted method would take 6+ parameters to carry state.
- The extracted method is used in exactly ONE place AND the inline version reads clearly.

The signal that an extraction is wrong: you cannot give the new method a name that adds information.

## When to extract a class

Same logic at a higher level:

YES extract when:
- A subset of methods + fields can be moved AND named after a real concept (`PagedQueryBuilder`, `SystemNameNormalizer`).
- Two distinct stakeholders edit different parts of the class for different reasons.
- A repository handler class accumulates infrastructure concerns (caching, logging) that have nothing to do with the original responsibility.

NO extract when:
- The new class would be a method bag with no identity (`OrderUtilities`).
- The split forces a confusing back-and-forth between the original and the new class to follow a single operation.

## Comments

A comment is a tax. It must pay for itself.

### When YES

- **Why a non-obvious choice was made**: `// Refresh BEFORE checking permission; permission depends on the refreshed role.`
- **A workaround for an external constraint**: `// Oracle's RAW(16) does not coerce from binary literal — convert via the driver.`
- **A hidden invariant the code relies on but cannot express**: `// Caller guarantees `Items` is sorted by CreatedAt descending; the binary search depends on it.`
- **A reference to a public document**: `// Per RFC 9457 section 4.2, "instance" is a URI relative to the request.`
- **A warning about a foot-gun**: `// Do NOT call this with `db` outside a transaction — partial writes will be visible.`

### When NO

- **Explaining WHAT**: well-named code already says what it does.
- **Restating the method signature**: `// Gets the system by id` above `GetSystemByIdAsync`.
- **History of changes**: that lives in git, not source.
- **Reference to the current task / PR / ticket**: belongs in the commit message or PR description, not the code. Rots over time.
- **TODO without a specific tracker**: `// TODO: improve this` is noise. Use `// TODO(NEXUS-123): handle the locale case`.

### The renaming test

When you are about to write a comment, ask: "Can I rename the variable / method / class so this comment becomes unnecessary?"

```csharp
// Before
int t = DateTimeOffset.UtcNow.AddDays(30).ToUnixTimeSeconds();  // 30 days from now in unix time

// After (no comment)
long thirtyDaysFromNowAsUnixSeconds = DateTimeOffset.UtcNow.AddDays(30).ToUnixTimeSeconds();
```

The rename absorbed the comment. The result is shorter to read mentally — no context switch between identifier and prose.

## XML doc comments

Mandatory on:

- Every controller action.
- Every cross-module public API (interfaces in `PublicContracts.csproj` when introduced).
- Every public type in `SharedKernel` consumed by other modules.

Optional on:

- Internal classes inside a module.
- Private methods (where XML comments cannot be referenced anyway).
- Tests.

XML doc structure for a controller action:

```csharp
/// <summary>
/// Creates a new order for the specified customer.
/// </summary>
/// <param name="request">The order data to create.</param>
/// <param name="ct">Cancellation token.</param>
/// <response code="201">Order created. The new ID is returned in the body and in the Location header.</response>
/// <response code="400">Validation failed.</response>
/// <response code="409">A system with that name already exists in the team.</response>
[HttpPost]
public async Task<IActionResult> Create(/* ... */) { /* ... */ }
```

`<summary>` is one sentence. The reader of the OpenAPI doc gets exactly enough to understand.

XML doc structure for a public method on a shared type:

```csharp
public static class ResultActionExtensions
{
    /// <summary>
    /// Maps a Result to an IActionResult, calling onSuccess when the result is success
    /// and onFailure when it is a failure.
    /// </summary>
    public static IActionResult Match(/* ... */) { /* ... */ }
}
```

XML doc comments do NOT replace good naming — they supplement it for consumer documentation.

## Region directives

Forbidden. `#region` / `#endregion` hide code from readers and signal that the class is too big. If you feel the need for regions, the class needs to be split.

## Whitespace inside a method

Use single blank lines to separate logical blocks:

```csharp
public async Task<Result<Guid>> Handle(CreateOrderCommand command, CancellationToken ct)
{
    // Validation block (handled by FluentValidation pipeline behavior; this is defensive)
    var existing = await db.Orders
        .AsNoTracking()
        .Where(o => o.CustomerId == command.CustomerId && o.Reference == command.Reference)
        .AnyAsync(ct);

    if (existing)
        return OrderErrors.ReferenceAlreadyTaken(command.Reference);

    // Construction
    var order = Order.Create(command.CustomerId, command.Reference, command.Notes, timeProvider.GetUtcNow());

    // Persistence
    db.Orders.Add(order);
    await db.SaveChangesAsync(ct);

    return order.Id.Value;
}
```

Blank lines act as "and now ..." separators. They are free; use them.

Two consecutive blank lines are forbidden. They suggest the unit should be split into two methods (do it).

## Line length

Soft target: 120 characters. Hard cap: 160. Beyond 160, the line is wrapped at a natural boundary (after an operator, after a parameter comma).

The .editorconfig does not enforce this — the team enforces it during review. Over-wide lines break diff tools and force horizontal scrolling.
