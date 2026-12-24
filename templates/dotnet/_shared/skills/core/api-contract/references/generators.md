# Generators: decision table

Versions from the npm registry, December 2026. Re-check before pinning.

| Generator | Output | State | Fit |
|---|---|---|---|
| `orval` 8.54.0 | Fetch functions, types and Zod 4 schemas, with each answer parsed. Optional TanStack Query hooks and MSW mocks | Several releases a month, Node >=22.19, no known vulnerabilities. Many development packages (about 300) | Default |
| `@hey-api/openapi-ts` 0.99.0 | Types, SDK, Zod 4 schemas, fetch client | 0.x, no stable release since 2026-06. Its exact pins bring 7 known vulnerabilities (cross-spawn, js-yaml, semver), so `pnpm audit` fails | Reconsider when it publishes again |
| `openapi-typescript` 7.13.0 | Types only (use with a thin `fetch` wrapper) | Stable. `openapi-fetch` and `openapi-react-query` go to maintenance mode (discussion #2559). peer `typescript ^5.x` while the template uses TypeScript 6 | Choose it when you want no runtime code from a generator, and accept hand-written Zod |
| Kiota | Multi-language clients | TypeScript was preview when researched; not verified in 2026-12 | Only for several client languages |
| NSwag | .NET-centric | Not researched; Swashbuckle-style tooling is not in the template | Skip |

OpenAPI 3.2 support was not verified for any generator: keep the document at 3.1.

## Zod rule

The templates say: "Parse every response with the Zod schema of the client generated from the API's OpenAPI document. Write a schema by hand, in the feature, only where none is generated."

- Types alone do not parse: a response that drifts at runtime passes `tsc`.
- The generator's Zod schemas are built from the same document, and `runtimeValidation` parses each response with them. This keeps the rule (every response is parsed) and removes the hand-written copy that can drift from the API.
- Therefore generated schemas replace hand-written response schemas. Hand-written Zod stays for forms (refinements, messages, UI-only shapes; extend a generated request schema where possible) and for endpoints outside the document.
- Dates arrive as strings: convert to `Temporal` in the feature, not in the generated code.
- Response validation costs runtime. Keep it on; turn it off per call only with a measured reason.

The template rule above already follows this.
