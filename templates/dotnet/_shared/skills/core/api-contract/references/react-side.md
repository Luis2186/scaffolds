# React side: generated client

Verified with `orval` 8.54.0, Zod 4 and TypeScript 6. The React SPA template already has all of this.

## Install

```bash
pnpm add -D -E orval
```

pnpm picks the newest version older than `minimumReleaseAge` (3 days). `esbuild`, which orval uses, asks to run an install script and does not need it: set `allowBuilds: { esbuild: false }` in `pnpm-workspace.yaml`.

`package.json`:

```json
"scripts": { "generate:api": "orval" }
```

## `orval.config.ts`

```ts
import { defineConfig } from "orval";

// Generates the client of the API from its OpenAPI document: pnpm generate:api. Never edit what it writes.
export default defineConfig({
  api: {
    input: "./openapi/v1.json",
    output: {
      target: "src/shared/api/generated/client.ts",
      schemas: { path: "src/shared/api/generated/schemas", type: "zod" },
      client: "fetch",
      mode: "single",
      clean: true,
      urlEncodeParameters: true,
      override: {
        header: false,
        // Each answer is parsed with its schema, and a refused request throws: see src/shared/api/problem.ts.
        fetch: { runtimeValidation: true, includeHttpResponseReturnType: false, forceSuccessResponse: true },
      },
    },
  },
});
```

`input` is a path inside the repo (single repo) or a file downloaded by a script from a pinned release tag (separate repos).

- `runtimeValidation` does not work with `override.mutator`: an own request function silently turns the validation off.
- An answer that succeeds without a JSON content type is returned without parsing it. An API that answers `TypedResults` never does that; a proxy in front of it could.

## Wiring

- The functions call relative addresses, so the pages and the API need the same origin (dev proxy; in production, the same host). For another origin set `output.baseUrl`, and add it to `connect-src`.
- A feature hook calls the generated function and keeps the template shape:

```ts
export function useOrder(id: string) {
  return useQuery({ queryKey: orderKeys.detail(id), queryFn: ({ signal }) => getOrder(id, { signal }) });
}
```

- A refused request throws. `problemOf(error)` (`src/shared/api/problem.ts` in the SPA template) reads its status and `code`: decide by them, never by the text.
- Lint and format: add `src/shared/api/generated` to `ignorePatterns` in `oxlint.config.ts`.
- Mark the folder `linguist-generated` in `.gitattributes` so reviews collapse it.

## Zod

See `generators.md`, section "Zod rule".
