---
name: api-contract
description: "Trigger: OpenAPI, API client, generated types, orval, contract drift, breaking change, oasdiff, stale client. TypeScript client generated from the ASP.NET Core OpenAPI document, checked in CI."
license: MIT
metadata:
  author: gentleman-programming
  version: "1.1"
---

## Activation Contract

- A React feature calls the .NET API, or an endpoint, DTO or status code of the API changes.
- Setting up or changing the OpenAPI document, the generator, or the CI jobs that guard them.
- A review finds a hand-typed response, or a client that no longer matches the API.

## Hard Rules

- The OpenAPI document that the API produces is the only contract. Never hand-edit it, and never hand-write a type or Zod schema for an endpoint the document describes.
- .NET: build-time generation with `Microsoft.Extensions.ApiDescription.Server` (`PrivateAssets="all"`), set `options.OpenApiVersion` explicitly to `OpenApi3_1`, and commit the document at `openapi/v1.json`.
- Startup code that needs a database or secrets must be skipped during build-time generation (entry assembly `GetDocument.Insider`).
- React: generate with `orval`, pinned to an exact version, as a devDependency. It must pass `minimumReleaseAge` and `pnpm audit`.
- Commit the generated output (`src/shared/api/generated/`). Never edit it by hand. Exclude it from oxlint and the formatter.
- CI fails when the output is stale: regenerate, then `git diff --exit-code`. Do this on both sides.
- CI fails a PR that breaks the document: `oasdiff breaking` against the base branch, `fail-on: ERR`. Not needed when the API and its only client are deployed together from one repo.
- Parse every response with the Zod schema that the generator produces (`fetch.runtimeValidation`), not a hand-written copy. Hand-written Zod is only for forms and for endpoints outside the document.
- Features keep TanStack Query hooks in `use-<thing>.ts` that call the generated functions (`client: "fetch"`). Do not generate the hooks.
- The generated functions must throw when the API refuses a request (`fetch.forceSuccessResponse`). Without it, a 404 comes back typed as a success.

## Decision Gates

| Situation | Action |
|---|---|
| API and React app in one repo | The React script reads `openapi/v1.json` directly |
| Separate repos | Publish the document as a release asset, and fetch a pinned tag in `generate:api` |
| Endpoint changes | Build the API, commit the document, run `pnpm generate:api`, commit both |
| Breaking change is intended | Add the new version beside the old one (`/v2`); never silently change `/v1` |
| Need types only, no runtime validation | `openapi-typescript`; see `references/generators.md` |
| Generator upgrade | Read its migration notes, bump the exact pin, regenerate, review the diff |

## Execution Steps

1. API: add the package and the properties from `references/dotnet-side.md`; build; commit `openapi/v1.json`.
2. React: add the generator, `orval.config.ts` and the `generate:api` script from `references/react-side.md`.
3. Run `pnpm generate:api`; import functions, types and schemas from the generated folder only.
4. Wire the feature hook to the generated function; delete any hand-written response schema it replaces.
5. Add the stale and breaking-change jobs from `references/ci.md`.
6. Run `pnpm typecheck`, `pnpm lint`, `pnpm test`.

## Output Contract

- The committed document, the generator config, the pinned dependency and the generated folder.
- A `generate:api` script and CI jobs for stale output and breaking changes.
- Feature hooks that call the generated functions, with no hand-typed response left.

## References

- [.NET side](references/dotnet-side.md)
- [React side](references/react-side.md)
- [Generators: decision table](references/generators.md)
- [CI jobs](references/ci.md)
