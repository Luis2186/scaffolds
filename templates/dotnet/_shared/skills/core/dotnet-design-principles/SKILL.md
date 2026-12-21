---
name: dotnet-design-principles
description: "Trigger: SOLID, DRY, KISS, YAGNI, design principles, code review, refactor, over-engineering, duplication. Applied .NET design principles for code review judgment."
license: MIT
metadata:
  author: scaffolds
  version: "1.1"
---

## Activation Contract

- Code review or refactor where a design judgment is needed (when to abstract, when to inline, when to add a layer).
- A teammate cites "SRP", "DRY", "KISS", or "YAGNI" as a reason and the application is non-obvious.
- A new pattern is being introduced and the cost vs benefit is unclear.
- An existing piece of code is suspected of over-engineering or under-engineering.

## Hard Rules

- Principles are heuristics, NOT laws. Cite the principle AND the cost it avoids; never cite a principle alone as justification.
- SRP: a class has ONE reason to change, not "one method". Splitting a class because it "does two things" is wrong if the two things change together.
- OCP: open for extension means "extension WITHOUT modifying stable code". It does NOT mean "every class needs an abstraction". Apply when the extension point is real.
- LSP: subtypes substitute for base types WITHOUT behavior surprise. If overriding a method changes the precondition or postcondition, LSP is violated.
- ISP: clients depend on the interfaces they USE. Splitting a big interface across many tiny ones for the sake of granularity is over-engineering.
- DIP: depend on abstractions WHERE the abstraction earns its keep (testing seams, swappable adapters). Do NOT abstract internal concrete types.
- DRY: eliminate repeated KNOWLEDGE, not repeated CODE. Two identical methods that represent different concepts must remain separate.
- Rule of Three: wait for the THIRD real occurrence of the same knowledge before extracting. Two is coincidence — you do not yet know which axes vary.
- DTOs per slice: each feature owns its request/response shapes. Never share DTOs between features to "avoid duplication" — they represent different contracts and will diverge.
- Share via the domain model: repeated business rules belong on domain entities, value objects, or domain services — NOT in a shared `*Helper`/`*Utils`/`*Common` grab-bag layer.
- KISS: minimize complexity for the READER, not lines of code. A 30-line clear method beats a 5-line clever one.
- YAGNI: build the abstraction the day you have a reason. Speculative flexibility ages worse than concrete code.
- When two principles conflict, the one that minimizes coupling for the CURRENT requirement wins. Future possibilities do not justify present complexity.

## Decision Gates

| Situation | Action |
|---|---|
| "Should I extract this method?" | YES if the same KNOWLEDGE appears in 3+ places. NO if 2 places that happen to look alike. See [dry-vs-coupling](references/dry-vs-coupling.md). |
| "Should I introduce an interface?" | YES if there is a real second implementation (a test fake counts), OR an external adapter. NO if "to be flexible". See [solid](references/solid.md) §DIP. |
| "Should I add a new abstraction layer?" | YES if it earns its keep TODAY. NO if "we might need it". See [kiss-and-yagni](references/kiss-and-yagni.md). |
| "This class has 200 lines, should I split?" | Read it. If two clear responsibilities change for different reasons, split. If it's one thing well-named, leave it. See [solid](references/solid.md) §SRP. |
| "These two methods look the same, should I DRY them?" | Ask what KNOWLEDGE they encode. If same → unify. If different concepts that coincidentally share shape → leave separate. |
| "Should I share this DTO across two features?" | NO. Each feature owns its request/response shape. They will diverge. See [duplication](references/duplication.md) §DTOs. |
| "Should I extract this repeated business rule?" | Only after the third occurrence. Check: can you name the knowledge in one specific sentence? If no → coincidence, leave it. If yes → extract into the domain model, not a helper class. See [duplication](references/duplication.md). |
| "Should I create a shared `*Helper`/`*Utils` class?" | NO. Name the concept it encodes. If it has a domain concept → put it there. If it's truly infrastructure (clock, hashing) → shared infra layer. If you can't name it → it's a grab-bag, reject it. |
| "Should I make this configurable?" | NO until two different real configurations exist. Premature configurability is the most expensive form of over-engineering. |
| "Should I add this design pattern?" | Only if the pattern's stated motivation matches the problem at hand. Patterns are tools, not goals. |

## Execution Steps

1. Read the code. Identify the CHANGE you are about to make (or audit).
2. Ask "what is the cost of the current shape that the change would relieve?" If you cannot name a specific cost (bug, friction, test difficulty), do NOT change.
3. If the change involves abstraction (new interface, new layer, new pattern), check Decision Gates above. If the gate is YES, proceed. If NO, write the inline solution.
4. After applying the change, re-read. The reader's complexity should be lower than before. If it is higher, revert.
5. Cite the principle in the commit / PR description WITH the cost it avoided. "SRP" alone is not a justification; "split because team-membership rules will be edited by HR independently of team rules" is.

## Output Contract

- Code that is reviewable cold (no shared context required to understand it).
- A short PR description citing principles WITH costs avoided.
- A teammate (or future-you) who reads the change months later understands WHY it is shaped this way.

## References

- [SOLID applied](references/solid.md)
- [DRY vs accidental coupling](references/dry-vs-coupling.md)
- [KISS and YAGNI](references/kiss-and-yagni.md)
- [Anti-patterns: principles misused](references/anti-patterns.md)
- [When to extract vs tolerate duplication](references/duplication.md)
