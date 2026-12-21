---
name: dotnet-code-conventions
description: "Trigger: code style, naming, method length, comments, async, null handling, file organization, code review, analyzers, pattern matching. .NET line-level coding conventions."
license: MIT
metadata:
  author: scaffolds
  version: "1.1"
---

## Activation Contract

- Writing or reviewing any C# code (controllers, handlers, entities, configurations, tests).
- Naming a new class, method, parameter, variable, file, or test.
- Deciding whether to add a comment, how to size a method, or how to compress a block.
- Resolving a code-style judgment that the formatter and analyzers cannot enforce.

## Hard Rules

- Names are self-explanatory. If a name needs a comment to explain WHAT it does, rename it instead.
- Methods target ≤ 20 lines; hard cap 40. Classes target ≤ 200 lines; hard cap 400. Files have ONE public type.
- Public methods take ≤ 4 parameters. At 5+, group them into a `record` Request/Query/Options type.
- Async methods carry the `Async` suffix and accept `CancellationToken` as the LAST parameter.
- Boolean members are prefixed `Is`, `Has`, `Can`, `Should`, or `Was`. No `Flag`, `Status` for booleans.
- Comments explain WHY when WHY is non-obvious. NEVER explain WHAT — well-named code already does that. NEVER reference the current task / PR / ticket inside source code.
- XML doc comments (`///`) are MANDATORY on controller actions and any cross-module public API. Optional elsewhere.
- `var` is used when the right-hand-side makes the type obvious. Use the explicit type when it does NOT.
- Primary constructors are the default for classes that take only collaborators. Use a classic constructor when the body needs setup logic.
- Result pattern (`Result`, `Result<T>`) carries expected failures. `throw` is reserved for programmer errors (broken invariants, violated preconditions).
- Nullable reference types are ON. `null!` is forbidden EXCEPT when paired with a comment justifying the specific case.
- `is null` over `== null`. Pattern matching over `switch` statements when it removes branches.
- NEVER `.Result`, `.Wait()`, `.GetAwaiter().GetResult()` on a Task — always `await` it.
- File organization order: fields → primary constructor → properties → public methods → private methods. Public before private. Static last.
- Compression that loses readability is rejected. The reader's clarity beats line count.
- Use `System.Threading.Lock` (C# 13+) for all lock objects. Never `lock(this)` or `new object()` as the lock target.
- `throw;` to rethrow. `throw ex;` is FORBIDDEN — it resets the stack trace.
- Static analyzers (`Meziantou.Analyzer`, `SonarAnalyzer.CSharp`, `Roslynator.Analyzers`) are declared in `Directory.Build.props` with `PrivateAssets=all` and enforced as errors via `TreatWarningsAsErrors=true`.
- Package versions are pinned centrally in `Directory.Packages.props` (`ManagePackageVersionsCentrally=true`). Individual `.csproj` files do not carry a `Version=` attribute.
- Pattern `not A or B` means `(not A) or B` — NOT `not (A or B)`. Always parenthesise when combining `not` with `or`/`and`.

## Decision Gates

| Situation | Action |
|---|---|
| Naming a method | If the name doesn't answer "what does it do and what does it return?", rename. See [naming](references/naming.md). |
| Method over 20 lines | If two responsibilities live in it, extract. If it's one straight-line algorithm, leave it (clarity > arbitrary size). |
| Class over 200 lines | Same as method — extract by reason-to-change, not by line count. |
| Tempted to add a comment | Ask "would a better name remove the need?". If yes, rename. If the answer is a non-obvious WHY, write the comment. See [size-and-comments](references/size-and-comments.md). |
| Method takes 5+ parameters | Introduce a `record` for the related ones (`CreateOrderRequest`, `PagedQueryParams`). |
| Function looks like a one-liner | If it stays readable expression-bodied, use `=>`. If it forces the reader to parse cleverness, use a block. |
| `var` vs explicit type | Use `var` when RHS shows the type (`var order = new Order(...)`). Use the explicit type when RHS hides it (`OrderResponse response = await sender.Send(...)`). |
| `is null` vs `== null` | `is null`. Always. |
| `null!` to silence compiler | Only with a comment. If you cannot articulate why, refactor. |
| Async signature | `Async` suffix + `CancellationToken ct` last + forward `ct` to every internal await. |
| Boolean property | Prefix `Is`/`Has`/`Can`/`Should`/`Was`. |
| Setting up or auditing build toolchain | Configure `Directory.Build.props` + `Directory.Packages.props` + `.editorconfig`. See [quality-toolchain](references/quality-toolchain.md). |
| Using `lock` with a non-public object | Use `System.Threading.Lock` (C# 13+) not `new object()`. See [csharp-language-features](references/csharp-language-features.md). |
| Writing or reviewing a `not` pattern | Check parentheses — `not A or B` ≠ `not (A or B)`. See [csharp-language-features](references/csharp-language-features.md). |
| Choosing or reviewing a primary constructor | Check mutable-parameter and double-copy-in-inheritance caveats. See [csharp-language-features](references/csharp-language-features.md). |
| Using new LINQ methods or collection expressions | Prefer `CountBy`, `AggregateBy`, `Index`, `Take(Range)`, `DistinctBy`, `[...]`. See [csharp-language-features](references/csharp-language-features.md). |
| Rethrowing an exception | Use bare `throw;`. Wrapping: `throw new X("context", ex)`. Never `throw ex;`. See [csharp-language-features](references/csharp-language-features.md). |
| Reviewing `required` members | Note constructor-bypass caveat and reflection-bypass at runtime. See [csharp-language-features](references/csharp-language-features.md). |

## Execution Steps

1. Before writing, name the operation in plain English. The method name is that sentence in PascalCase verb-first form.
2. Write the method. If it grows past ~20 lines, ask whether it is doing two things; if yes, extract; if no, leave it.
3. Decide on `var` per line based on whether the RHS shows the type to the reader.
4. Add XML docs on public API surfaces (controllers, cross-module contracts). Skip elsewhere unless a non-obvious WHY needs capture.
5. Read the result cold. Pretend you have no context. If a comment would help the cold reader, rename first; comment only if rename cannot solve it.
6. Run the formatter. Anything the analyzer flags is law — do not suppress without a comment.

## Output Contract

- Code where every public symbol has a self-explanatory name.
- Methods short enough to be read in one screen.
- Comments that explain WHY when WHY is non-obvious; otherwise, no noise.
- Public APIs documented with XML docs.
- Async patterns respected (suffix, ct, no blocking).
- Null-safety annotations honest (no `null!` without justification).

## References

- [Naming](references/naming.md)
- [Size and comments](references/size-and-comments.md)
- [Style](references/style.md)
- [Runtime patterns](references/runtime-patterns.md)
- [Anti-patterns](references/anti-patterns.md)
- [Quality toolchain](references/quality-toolchain.md)
- [C# language features](references/csharp-language-features.md)
