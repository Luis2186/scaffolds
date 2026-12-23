# React side: generated client

Verified against heyapi.dev docs and the npm registry (`@hey-api/openapi-ts` 0.99.0 latest: Node >=22.18, ESM, peer `typescript >=5.5.3 || >=6.0.0`). The templates run Node 24 and TypeScript 6.

## Install

```bash
pnpm add -D -E @hey-api/openapi-ts@<exact-version, at least 0.97.3>
```

Pick the newest version that is older than `minimumReleaseAge` (3 days) and not below 0.97.3. The generator is 0.x: every minor can break, so keep the exact pin and read its migration notes before bumping.

`package.json`:

```json
"scripts": { "generate:api": "openapi-ts" }
```

## `openapi-ts.config.ts`

```ts
import { defineConfig } from "@hey-api/openapi-ts";

export default defineConfig({
  input: "../api/openapi/v1.json",
  output: { path: "src/shared/api/generated" },
  plugins: [
    "@hey-api/typescript",
    "zod",
    { name: "@hey-api/sdk", validator: true },
    "@hey-api/client-fetch",
  ],
});
```

`input` is a path inside the repo (single repo) or a file downloaded by a script from a pinned release tag (separate repos). Check the plugin option names against the installed version: they are the part that changes between 0.x minors.

## Wiring

- Set the client `baseUrl` once, in `src/shared/api/client.ts`, from the same origin the template already uses (dev proxy, `connect-src` in production).
- A feature hook calls the generated SDK function and keeps the template shape:

```ts
export function useItems() {
  return useQuery({ queryKey: itemKeys.list(), queryFn: () => getItems({ throwOnError: true }) });
}
```

- Lint and format: add `src/shared/api/generated` to `ignorePatterns` in `oxlint.config.ts`.
- Mark the folder `linguist-generated` in `.gitattributes` so reviews collapse it.

## Zod

See `generators.md`, section "Zod rule".
