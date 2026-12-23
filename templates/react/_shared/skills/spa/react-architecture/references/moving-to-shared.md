# Moving code to `src/shared`

## Criteria (all must hold)

1. A third place needs it (two copies are tolerated), or it is truly general from the start (generic UI, a helper with no feature words).
2. It names no feature, entity, or business rule.
3. Its imports are packages or other `shared` code only.

## Layout

| Folder | Holds |
|---|---|
| `src/shared/ui/` | Generic components: button, dialog, field (no data fetching) |
| `src/shared/lib/` | Helpers: `query-client.ts`, the HTTP client module, formatters |

Create the subfolder when its first file arrives.

## Procedure

1. Move the file; fix imports in the callers (relative paths).
2. Strip anything domain-specific: pass it in through props or arguments.
3. Move or write its test beside it.
4. Run `pnpm lint` (boundary rule), `pnpm typecheck`, `pnpm test`.

## HTTP client

One module in `src/shared/lib` builds requests (base URL, JSON, error mapping). Features call it from their hooks and parse the result with the generated client's Zod schema, or a hand-written one where none is generated. No other module constructs a client or calls `fetch` directly. Origin of the API: see `AGENTS.md` (`Call an API`).

## Does not belong

Feature query keys, Zod schemas of a domain entity, route definitions, anything importing `src/features` or `src/app`.

## Not yet

Several apps need the same components: move to a pnpm workspace with a shared `ui` package (`AGENTS.md`, "When to move on").
