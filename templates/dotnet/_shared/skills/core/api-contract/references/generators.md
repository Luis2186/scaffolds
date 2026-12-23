# Generators: decision table

Versions from the npm registry, December 2026. Re-check before pinning.

| Generator | Output | State | Fit |
|---|---|---|---|
| `@hey-api/openapi-ts` 0.99.0 | Types, SDK, Zod 4 schemas, optional TanStack Query options, fetch client | 0.x, breaking minors, Node >=22.18, ESM. CVE-2026-48819 (prototype pollution in `params.gen.ts`): fixed in 0.97.3 | Default: only option that makes types, SDK and Zod from one run |
| `openapi-typescript` 7.13.0 | Types only (use with a thin `fetch` wrapper) | Stable. Maintainer announced in discussion #2559 (2025-12-29) that `openapi-fetch` and `openapi-react-query` go to maintenance mode. peer `typescript ^5.x` while the template uses TypeScript 6: check the peer warning | Choose it when you want no runtime code from a generator, and accept hand-written Zod |
| `orval` 8.55.0 | TanStack Query hooks, Zod, MSW mocks | Node >=22.19 | Choose it only if you drop the rule that hooks live in `use-<thing>.ts` |
| Kiota | Multi-language clients | TypeScript was preview when researched; not verified in 2026-12 | Only for several client languages |
| NSwag | .NET-centric | Not researched; Swashbuckle-style tooling is not in the template | Skip |

OpenAPI 3.2 support was not verified for any generator: keep the document at 3.1.

## Zod rule

The templates say: "Describe the response with a Zod schema in the feature, and parse every response with it."

- Types alone do not parse: a response that drifts at runtime passes `tsc`.
- The generator's Zod schemas are built from the same document, and the SDK `validator` option parses each response with them. This keeps the rule (every response is parsed) and removes the hand-written copy that can drift from the API.
- Therefore generated schemas replace hand-written response schemas. Hand-written Zod stays for forms (refinements, messages, UI-only shapes; extend a generated request schema where possible) and for endpoints outside the document.
- Dates arrive as strings: convert to `Temporal` in the feature, not in the generated code.
- Response validation costs runtime. Keep it on; turn it off per call only with a measured reason.

The template wording ("in the feature") should change to "from the generated client; a hand-written schema only where none is generated". The skill does not edit the template rule.
